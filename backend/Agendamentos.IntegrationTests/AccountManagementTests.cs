using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class AccountManagementTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private async Task<(HttpClient Client, UserDto User, string Password)> Manager(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        await using var scope = api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountAdministration>().GrantManagerAsync(email, default);
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user, password);
    }

    [Fact]
    public async Task ExistingAttendantCannotAdministerAccountsWithoutExplicitPermission()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/contas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/contas/convites", new { email = "new@example.test", nome = "Nova", papel = "Atendente", gerenciaContas = false })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Empty(await db.AccountLinks.ToListAsync());
    }

    [Fact]
    public async Task InvitationSetsPasswordOnceAndStoresOnlyHashOfLink()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, _, _) = await Manager(api);
        using (client)
        {
            var response = await client.PostAsJsonAsync("/api/contas/convites", new { email = "invite@example.test", nome = "Convidada", papel = "Atendente", gerenciaContas = false });
            response.EnsureSuccessStatusCode();
            var link = (await response.Content.ReadFromJsonAsync<AccountLinkDto>())!;
            await using var db = Fixture.CreateContext();
            var pending = await db.Users.AsNoTracking().SingleAsync(x => x.Email == "invite@example.test");
            Assert.True(pending.PendingInvitation);
            var stored = await db.AccountLinks.SingleAsync();
            Assert.NotEqual(link.Token, stored.TokenHash);
            Assert.Equal(AccountSecrets.Hash(link.Token), stored.TokenHash);
            using var anonymous = api.CreateClient();
            var password = TestApi.Password();
            Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = link.Token, senha = "short" })).StatusCode);
            Assert.Null((await db.AccountLinks.AsNoTracking().SingleAsync()).UsedAt);
            Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = link.Token, senha = password })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = link.Token, senha = password })).StatusCode);
            Assert.NotNull((await db.AccountLinks.AsNoTracking().SingleAsync()).UsedAt);
            Assert.False((await db.Users.AsNoTracking().SingleAsync(x => x.Id == pending.Id)).PendingInvitation);
            Assert.False((await db.Users.AsNoTracking().SingleAsync(x => x.Id == pending.Id)).EmailConfirmed);
            Assert.Equal(HttpStatusCode.OK, (await anonymous.PostAsJsonAsync("/api/auth/login", new { email = pending.Email, senha = password })).StatusCode);
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "AcessoDefinido"));
        }
    }

    [Fact]
    public async Task ReissuedAndExpiredLinksCannotBeUsed()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, _, _) = await Manager(api);
        using (client)
        {
            var (user, _, _) = await api.AccountAsync();
            var first = await (await client.PostAsync($"/api/contas/{user.Id}/link", null)).Content.ReadFromJsonAsync<AccountLinkDto>();
            var second = await (await client.PostAsync($"/api/contas/{user.Id}/link", null)).Content.ReadFromJsonAsync<AccountLinkDto>();
            using var anonymous = api.CreateClient();
            Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = first!.Token, senha = TestApi.Password() })).StatusCode);
            await using var db = Fixture.CreateContext();
            var hash = AccountSecrets.Hash(second!.Token);
            await db.AccountLinks.Where(x => x.TokenHash == hash).ExecuteUpdateAsync(set => set.SetProperty(x => x.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
            Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = second.Token, senha = TestApi.Password() })).StatusCode);
            Assert.Equal(0, await db.AccountLinks.CountAsync(x => x.UsedAt != null));
        }
    }

    [Fact]
    public async Task BlockingRevokesTokensAndUnblockingDoesNotRestoreOldTokens()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (manager, _, _) = await Manager(api);
        using (manager)
        {
            var (user, email, password) = await api.AccountAsync();
            using var member = api.CreateClient();
            member.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(member, email, password));
            Assert.Equal(HttpStatusCode.OK, (await manager.PutAsJsonAsync($"/api/contas/{user.Id}", new { habilitada = false, gerenciaContas = false })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/clientes")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await member.PostAsJsonAsync("/api/auth/login", new { email, senha = password })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await manager.PutAsJsonAsync($"/api/contas/{user.Id}", new { habilitada = true, gerenciaContas = false })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/clientes")).StatusCode);
            member.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(member, email, password));
            Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/clientes")).StatusCode);
        }
    }

    [Fact]
    public async Task LastManagerAndMissingAccessFlagsAreProtected()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, manager, _) = await Manager(api);
        using (client)
        {
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/contas/{manager.Id}", new { habilitada = false, gerenciaContas = false })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/contas/{manager.Id}", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/contas/convites", new { nome = "Sem papel", email = "missing@example.test" })).StatusCode);
            await using var db = Fixture.CreateContext();
            Assert.True(await db.Users.AnyAsync(x => x.Id == manager.Id && x.CanManageUsers && x.AccessEnabled));
        }
    }

    [Fact]
    public async Task ProviderAccountCanReadHistoryWhileProfessionalIsInactive()
    {
        var data = await BookingSetup.Create(Fixture, true);
        await using var db = Fixture.CreateContext();
        await db.Prestadores.Where(x => x.Id == data.Provider.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.Ativo, false));
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync(PapelUsuario.Prestador, data.Provider.Id);
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/agendamentos?data={data.Date:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/contas")).StatusCode);
    }

    [Fact]
    public async Task ConcurrentLinkConsumptionChangesPasswordOnlyOnce()
    {
        var barrier = new TwoReads("FROM \"AccountLinks\"");
        await using var api = WithBarrier(barrier);
        var (manager, _, _) = await Manager(api);
        using (manager)
        {
            var (user, _, _) = await api.AccountAsync();
            var link = await (await manager.PostAsync($"/api/contas/{user.Id}/link", null)).Content.ReadFromJsonAsync<AccountLinkDto>();
            barrier.Enabled = true;
            using var first = api.CreateClient(); using var second = api.CreateClient();
            var responses = await Task.WhenAll(first.PostAsJsonAsync("/api/acesso/definir-senha", new { token = link!.Token, senha = TestApi.Password() }),
                second.PostAsJsonAsync("/api/acesso/definir-senha", new { token = link.Token, senha = TestApi.Password() }));
            Assert.Equal(2, barrier.HeldReads);
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NoContent);
            Assert.Single(responses, x => x.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
            await using var db = Fixture.CreateContext();
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "AcessoDefinido"));
        }
    }

    [Fact]
    public async Task ConcurrentManagerRemovalKeepsOneEnabledManager()
    {
        var barrier = new TwoReads("SELECT count(*)::int");
        await using var api = WithBarrier(barrier);
        var (first, firstUser, _) = await Manager(api);
        var (second, secondUser, _) = await Manager(api);
        using (first) using (second)
        {
            barrier.Enabled = true;
            var responses = await Task.WhenAll(first.PutAsJsonAsync($"/api/contas/{secondUser.Id}", new { habilitada = false, gerenciaContas = false }),
                second.PutAsJsonAsync($"/api/contas/{firstUser.Id}", new { habilitada = false, gerenciaContas = false }));
            Assert.Equal(2, barrier.HeldReads);
            Assert.True(responses.All(x => x.StatusCode != HttpStatusCode.InternalServerError), barrier.Fault);
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, x => x.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Conflict);
            await using var db = Fixture.CreateContext();
            Assert.Equal(1, await db.Users.CountAsync(x => x.CanManageUsers && x.AccessEnabled));
        }
    }

    [Fact]
    public async Task MigrationPreservesExistingAccountEnabledWithoutGrantingManagement()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260908135612_PreventBookingOverlap");
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AspNetUsers" ("Id","Nome","Papel","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled","LockoutEnabled","AccessFailedCount")
            VALUES ({id},'Conta anterior','Atendente',false,false,false,true,0)
            """);
        await db.Database.MigrateAsync();
        var existing = await db.Users.SingleAsync(x => x.Id == id);
        Assert.True(existing.AccessEnabled);
        Assert.False(existing.CanManageUsers);
        Assert.False(existing.PendingInvitation);
    }

    private TestApi WithBarrier(TwoReads barrier) => new(Fixture.ConnectionString, services =>
    {
        services.Insert(0, ServiceDescriptor.Singleton<IExceptionHandler>(new FaultRecorder(barrier)));
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new Factory(Fixture.ConnectionString, barrier));
        services.RemoveAll<AppDbContext>();
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
    });
    private sealed class Factory(string connection, DbCommandInterceptor interceptor) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).AddInterceptors(interceptor).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class FaultRecorder(TwoReads barrier) : IExceptionHandler
    {
        public ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
        { barrier.Fault = exception.ToString(); return ValueTask.FromResult(false); }
    }
    private sealed class TwoReads(string marker) : DbCommandInterceptor
    {
        private int _reads;
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? Fault { get; set; }
        public bool Enabled { get; set; }
        public int HeldReads => Math.Min(2, _reads);
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && command.CommandText.Contains(marker, StringComparison.Ordinal))
            {
                var number = Interlocked.Increment(ref _reads);
                if (number == 2) _both.TrySetResult();
                if (number <= 2) await _both.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            }
            return result;
        }
    }
}
