using Agendamentos.Api.Data;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class CommitRetryTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ActualSerializableCommitFailureRepeatsWithFreshTransaction()
    {
        await using var seed = Fixture.CreateContext();
        var first = new Cliente { Nome = "Primeiro", Telefone = "000000000" };
        var second = new Cliente { Nome = "Segundo", Telefone = "000000000" };
        seed.Clientes.AddRange(first, second);
        await seed.SaveChangesAsync();
        var read = new Rendezvous(); var flushed = new Rendezvous();
        var unit = new UnitOfWork(new Factory(Fixture.ConnectionString));
        var attempts = 0;
        async Task<bool> Change(Guid id) => await unit.WriteAsync(async (repository, ct) =>
        {
            Interlocked.Increment(ref attempts);
            var active = await repository.ListAsync<Cliente>(true, ct);
            if (active.Count < 2) return false;
            await read.Wait(ct);
            active.Single(x => x.Id == id).Ativo = false;
            await repository.FlushAsync(ct);
            // As duas escritas chegaram ao banco antes de permitir qualquer COMMIT.
            await flushed.Wait(ct);
            return true;
        }, default);
        var results = await Task.WhenAll(Change(first.Id), Change(second.Id));
        Assert.Equal(2, flushed.Arrivals);
        Assert.True(attempts >= 3);
        Assert.Single(results, x => x);
        await using var verified = Fixture.CreateContext();
        Assert.Equal(1, await verified.Clientes.CountAsync(x => x.Ativo));
    }
    private sealed class Factory(string connection) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class Rendezvous
    {
        private int _arrivals;
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Arrivals => _arrivals;
        public async Task Wait(CancellationToken ct)
        {
            if (Interlocked.Increment(ref _arrivals) == 2) _ready.TrySetResult();
            await _ready.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
        }
    }
}
