using System.Data.Common;
using Agendamentos.Api.Data;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Repositories;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class TransactionTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private UnitOfWork Unit(DbTransactionInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString);
        if (interceptor is not null) options.AddInterceptors(interceptor);
        return new(new PooledDbContextFactory<AppDbContext>(options.Options));
    }
    [Fact]
    public async Task FailureRollsBackChanges()
    {
        var (customer, _, _) = await Fixture.SeedAsync();
        await Assert.ThrowsAsync<BusinessException>(() => Unit().WriteAsync<bool>(async (r, ct) =>
        {
            (await r.FindAsync<Cliente>(customer.Id, ct))!.Nome = "Não persistir";
            throw BusinessException.Invalid();
        }, CancellationToken.None));
        await using var db = Fixture.CreateContext();
        Assert.Equal(customer.Nome, (await db.Clientes.FindAsync(customer.Id))!.Nome);
    }
    [Fact]
    public async Task RealSerializableConflictRepeatsWholeOperation()
    {
        var (customer, _, _) = await Fixture.SeedAsync();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        var attempts = new int[2];
        async Task<bool> Execute(int index) => await Unit().WriteAsync(async (r, ct) =>
        {
            attempts[index]++;
            var entity = (await r.FindAsync<Cliente>(customer.Id, ct))!;
            if (attempts[index] == 1)
            {
                if (Interlocked.Increment(ref reads) == 2) ready.SetResult();
                await ready.Task.WaitAsync(TimeSpan.FromSeconds(30), ct);
            }
            entity.Nome += index.ToString();
            return true;
        }, CancellationToken.None);
        await Task.WhenAll(Execute(0), Execute(1));
        Assert.Equal(3, attempts.Sum());
        await using var db = Fixture.CreateContext();
        var name = (await db.Clientes.FindAsync(customer.Id))!.Nome;
        Assert.True(name == customer.Nome + "01" || name == customer.Nome + "10");
    }
    [Fact]
    public async Task FailureAtCommitRollsBackAndRetriesWithoutDuplicateInsert()
    {
        var fault = new CommitFailure(1);
        var name = Guid.NewGuid().ToString("N");
        var attempts = 0;
        await Unit(fault).WriteAsync((r, ct) =>
        {
            attempts++;
            r.Add(new Cliente { Nome = name, Telefone = "123" });
            return Task.FromResult(true);
        }, CancellationToken.None);
        Assert.Equal(2, attempts);
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.Clientes.Where(x => x.Nome == name).ToListAsync());
    }
    [Fact]
    public async Task RetryLimitLeavesNoPartialWrite()
    {
        var fault = new CommitFailure(3);
        var name = Guid.NewGuid().ToString("N");
        var error = await Assert.ThrowsAsync<BusinessException>(() => Unit(fault).WriteAsync((r, ct) =>
        {
            r.Add(new Cliente { Nome = name, Telefone = "123" });
            return Task.FromResult(true);
        }, CancellationToken.None));
        Assert.Equal("CONCORRENCIA_REPETIR", error.Code);
        Assert.Equal(3, fault.Calls);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Clientes.Where(x => x.Nome == name).ToListAsync());
    }
    private sealed class CommitFailure(int failures) : DbTransactionInterceptor
    {
        public int Calls { get; private set; }
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (++Calls <= failures) throw new PostgresException("Falha de teste", "ERROR", "ERROR", PostgresErrorCodes.SerializationFailure);
            return ValueTask.FromResult(result);
        }
    }
}
