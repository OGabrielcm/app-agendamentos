using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyFoundationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid UserId)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    [Fact]
    public async Task CompanyStartsUnsubscribedAndOnlyOwnerCanConfigureItsSpaces()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        var (outsider, _) = await User(api);
        using (owner)
        using (outsider)
        {
            var created = await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Barbearia Central" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var company = (await created.Content.ReadFromJsonAsync<EmpresaDto>())!;
            Assert.Equal(ownerId, company.ProprietarioId);
            Assert.Equal(5, company.LimiteEspacos);
            Assert.False(company.AssinaturaAtiva);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v2/empresas/{company.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v2/empresas/{company.Id}/espacos")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Invasão" })).StatusCode);
            for (var i = 0; i < 5; i++)
                Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = $"Cadeira {i + 1}" })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Sexta" })).StatusCode);
            await using var db = Fixture.CreateContext();
            Assert.Equal(5, await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == company.Id));
            Assert.True(await db.AuditEvents.AnyAsync(x => x.EmpresaId == company.Id && x.ActorId == ownerId && x.Action == "Empresa.Criada"));
        }
    }

    [Fact]
    public async Task FinancePermissionIsOffByDefaultScopedToOneCompanyAndRevocable()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        var (attendant, attendantId) = await User(api);
        using (owner)
        using (attendant)
        {
            var a = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa A" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
            var b = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa B" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
            var membership = new VinculoEmpresa { EmpresaId = a.Id, UsuarioId = attendantId, Papel = PapelVinculo.Atendente, Estado = EstadoVinculo.Ativo };
            await using (var db = Fixture.CreateContext())
            {
                db.VinculosEmpresa.Add(membership);
                await db.SaveChangesAsync();
            }
            await using (var scope = api.Services.CreateAsyncScope())
            {
                var service = scope.ServiceProvider.GetRequiredService<CompanyService>();
                Assert.False(await service.HasPermissionAsync(attendantId, a.Id, FuncoesEmpresa.FinanceiroDashboardLer, default));
                Assert.True(await service.HasPermissionAsync(attendantId, a.Id, FuncoesEmpresa.AgendaGerir, default));
                Assert.False(await service.HasPermissionAsync(attendantId, b.Id, FuncoesEmpresa.AgendaGerir, default));
            }
            var url = $"/api/v2/empresas/{a.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.FinanceiroDashboardLer}";
            Assert.Equal(HttpStatusCode.NotFound, (await attendant.PutAsJsonAsync(url, new { conceder = true })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/v2/empresas/{a.Id}/vinculos/{membership.Id}/funcoes/AssinaturaGerir", new { conceder = true })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(url, new { conceder = true })).StatusCode);
            await using (var scope = api.Services.CreateAsyncScope())
            {
                var service = scope.ServiceProvider.GetRequiredService<CompanyService>();
                Assert.True(await service.HasPermissionAsync(attendantId, a.Id, FuncoesEmpresa.FinanceiroDashboardLer, default));
                Assert.False(await service.HasPermissionAsync(attendantId, b.Id, FuncoesEmpresa.FinanceiroDashboardLer, default));
            }
            Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(url, new { conceder = false })).StatusCode);
            await using (var scope = api.Services.CreateAsyncScope())
                Assert.False(await scope.ServiceProvider.GetRequiredService<CompanyService>()
                    .HasPermissionAsync(attendantId, a.Id, FuncoesEmpresa.FinanceiroDashboardLer, default));
            await using var evidence = Fixture.CreateContext();
            Assert.Equal(2, await evidence.AuditEvents.CountAsync(x => x.EmpresaId == a.Id && x.ActorId == ownerId && x.ResourceId == membership.Id));
        }
    }

    [Fact]
    public async Task OwnerCanRevokeDefaultPermissionsAndDelegateSpaceManagement()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        var (attendant, attendantId) = await User(api);
        using (owner)
        using (attendant)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var membership = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = attendantId,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Ativo
            };
            await using (var db = Fixture.CreateContext())
            {
                db.VinculosEmpresa.Add(membership);
                await db.SaveChangesAsync();
            }

            var url = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.AgendaGerir}";
            var listUrl = $"/api/v2/empresas/{company.Id}/vinculos";
            Assert.Contains(FuncoesEmpresa.AgendaGerir,
                (await owner.GetFromJsonAsync<VinculoDto[]>(listUrl))!.Single().Funcoes);
            Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(url, new { conceder = false })).StatusCode);
            Assert.DoesNotContain(FuncoesEmpresa.AgendaGerir,
                (await owner.GetFromJsonAsync<VinculoDto[]>(listUrl))!.Single().Funcoes);
            await using (var scope = api.Services.CreateAsyncScope())
                Assert.False(await scope.ServiceProvider.GetRequiredService<CompanyService>()
                    .HasPermissionAsync(attendantId, company.Id, FuncoesEmpresa.AgendaGerir, default));

            Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(url, new { conceder = true })).StatusCode);
            Assert.Contains(FuncoesEmpresa.AgendaGerir,
                (await owner.GetFromJsonAsync<VinculoDto[]>(listUrl))!.Single().Funcoes);
            await using (var scope = api.Services.CreateAsyncScope())
                Assert.True(await scope.ServiceProvider.GetRequiredService<CompanyService>()
                    .HasPermissionAsync(attendantId, company.Id, FuncoesEmpresa.AgendaGerir, default));

            var spacesUrl = $"/api/v2/empresas/{company.Id}/espacos";
            var spacePermissionUrl = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.EspacosGerir}";
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PostAsJsonAsync(spacesUrl, new { nome = "Cadeira" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await owner.PutAsJsonAsync(spacePermissionUrl, new { conceder = true })).StatusCode);
            Assert.Equal(HttpStatusCode.Created,
                (await attendant.PostAsJsonAsync(spacesUrl, new { nome = "Cadeira" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await owner.PutAsJsonAsync(spacePermissionUrl, new { conceder = false })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PostAsJsonAsync(spacesUrl, new { nome = "Outra cadeira" })).StatusCode);

            await using var evidence = Fixture.CreateContext();
            Assert.False(await evidence.PermissoesVinculo.AnyAsync(x => x.VinculoId == membership.Id));
        }
    }

    [Fact]
    public async Task SimultaneousSpaceCreationNeverExceedsPlanCapacity()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Quatro cadeiras" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
            for (var i = 0; i < 4; i++)
                (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = $"Cadeira {i}" })).EnsureSuccessStatusCode();
            var first = owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Extra A" });
            var second = owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Extra B" });
            var responses = await Task.WhenAll(first, second);
            var outcomes = await Task.WhenAll(responses.Select(async response =>
                $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}"));
            var details = string.Join(" | ", outcomes);
            Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Created) == 1, details);
            Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Conflict) == 1, details);
            await using var db = Fixture.CreateContext();
            Assert.Equal(5, await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == company.Id && x.Ativo));
        }
    }

    [Fact]
    public async Task DeadlockAtSpaceCommitReturnsConflictWithoutCreatingSpace()
    {
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                    .AddInterceptors(new RejectSpaceCommit()).Options));
        });
        var (owner, _) = await User(api);
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Teste de deadlock" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var response = await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Sala" });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("CONCORRENCIA_REPETIR", (await response.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("codigo").GetString());
            await using var db = Fixture.CreateContext();
            Assert.False(await db.EspacosEmpresa.AnyAsync(x => x.EmpresaId == company.Id));
        }
    }

    [Fact]
    public async Task UnexpectedSpaceDatabaseErrorLogsOnlySafeDiagnostics()
    {
        const string marker = "private-diagnostic-marker";
        var diagnostics = new SafeErrorLogger();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                    .AddInterceptors(new RejectSpaceCommit("55P03", marker)).Options));
            services.AddSingleton<ILogger<ApiExceptionHandler>>(diagnostics);
        });
        var (owner, _) = await User(api);
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Teste de diagnóstico" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var response = await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Sala" });
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            using var payload = JsonDocument.Parse(body);
            Assert.Equal("ERRO_INTERNO", payload.RootElement.GetProperty("codigo").GetString());
            Assert.Contains("55P03", diagnostics.Message);
            Assert.DoesNotContain(marker, diagnostics.Message);
            Assert.DoesNotContain(marker, body);
            await using var db = Fixture.CreateContext();
            Assert.False(await db.EspacosEmpresa.AnyAsync(x => x.EmpresaId == company.Id));
        }
    }

    private sealed class SafeErrorLogger : ILogger<ApiExceptionHandler>
    {
        public string Message { get; private set; } = "";
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Message = formatter(state, exception);
    }

    private sealed class RejectSpaceCommit(string code = PostgresErrorCodes.DeadlockDetected,
        string message = "Deadlock controlado") : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<EspacoEmpresa>().Any() == true)
                throw new PostgresException(message, "ERROR", "ERROR", code);
            return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task MigrationKeepsLegacyUsersClientsAndBookingsUnassigned()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
        await using var db = new AppDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20260909023653_AddOperationsState");
        var user = new Usuario
        {
            Id = Guid.NewGuid(),
            Nome = "Gestor antigo",
            Papel = PapelUsuario.Atendente,
            UserName = "old@example.test",
            NormalizedUserName = "OLD@EXAMPLE.TEST",
            Email = "old@example.test",
            NormalizedEmail = "OLD@EXAMPLE.TEST"
        };
        var client = new Cliente { Nome = "Cliente antigo", Telefone = "999999999" };
        var service = new Servico { Nome = "Serviço antigo", DuracaoMinutos = 30 };
        db.AddRange(user, client, service);
        await db.SaveChangesAsync();
        var booking = new Agendamento
        {
            ClienteId = client.Id,
            ServicoId = service.Id,
            Data = new DateOnly(2030, 1, 7),
            HoraInicio = new(8, 0),
            HoraFim = new(8, 30)
        };
        db.Agendamentos.Add(booking);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await db.Database.MigrateAsync();

        Assert.True(await db.Users.AnyAsync(x => x.Id == user.Id));
        Assert.True(await db.Clientes.AnyAsync(x => x.Id == client.Id));
        Assert.True(await db.Servicos.AnyAsync(x => x.Id == service.Id));
        Assert.True(await db.Agendamentos.AnyAsync(x => x.Id == booking.Id));
        Assert.Empty(await db.Empresas.ToListAsync());
        Assert.Empty(await db.VinculosEmpresa.ToListAsync());
        Assert.Empty(await db.ContextCustomers.ToListAsync());
        Assert.Empty(await db.ContextServices.ToListAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }
}
