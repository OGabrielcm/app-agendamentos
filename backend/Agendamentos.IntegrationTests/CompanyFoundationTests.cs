using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyFoundationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private TestApi RejectCommit(DbTransactionInterceptor interceptor) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                .AddInterceptors(interceptor).Options));
    });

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
    public async Task SpaceMaintenanceProtectsInvitationsAndCapacityWithoutDeletingHistory()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        var (professional, professionalId) = await User(api);
        var (outsider, _) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var outsiderClient = outsider;
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Espaços" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;
        var spacesPath = $"/api/v2/empresas/{company.Id}/espacos";
        var first = (await (await owner.PostAsJsonAsync(spacesPath, new { nome = "Sala 1" }))
            .Content.ReadFromJsonAsync<EspacoDto>())!;
        var firstPath = $"{spacesPath}/{first.Id}";
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PutAsJsonAsync(firstPath, new { nome = "Invasão", ativo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync(firstPath, new { nome = "Sala", ativo = (bool?)null })).StatusCode);
        var renamed = (await (await owner.PutAsJsonAsync(firstPath,
            new { nome = "Sala principal", ativo = true })).Content.ReadFromJsonAsync<EspacoDto>())!;
        Assert.Equal("Sala principal", renamed.Nome);
        for (var i = 0; i < 4; i++)
            (await owner.PostAsJsonAsync(spacesPath, new { nome = $"Sala extra {i}" })).EnsureSuccessStatusCode();

        await using (var db = Fixture.CreateContext())
        {
            var member = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = professionalId,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Ativo
            };
            db.VinculosEmpresa.Add(member);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound,
            (await professional.PutAsJsonAsync(firstPath,
                new { nome = "Sem permissão", ativo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PutAsJsonAsync(firstPath,
                new { nome = "Sala principal", ativo = false })).StatusCode);
        var sixth = (await (await owner.PostAsJsonAsync(spacesPath, new { nome = "Sala nova" }))
            .Content.ReadFromJsonAsync<EspacoDto>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PutAsJsonAsync(firstPath,
                new { nome = "Sala principal", ativo = true })).StatusCode);
        (await owner.PutAsJsonAsync($"{spacesPath}/{sixth.Id}",
            new { nome = "Sala nova", ativo = false })).EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(firstPath,
            new { nome = "Sala principal", ativo = true })).EnsureSuccessStatusCode();

        await using (var db = Fixture.CreateContext())
        {
            var invitation = new CompanyInvitation
            {
                CompanyId = company.Id,
                InviteeId = professionalId,
                Role = PapelVinculo.Profissional,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(7),
                Periods = [new ContractedPeriod
                {
                    SpaceId = first.Id, DayOfWeek = 1,
                    StartsAt = new TimeOnly(8, 0), EndsAt = new TimeOnly(12, 0)
                }]
            };
            db.CompanyInvitations.Add(invitation);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PutAsJsonAsync(firstPath,
                new { nome = "Sala principal", ativo = false })).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var invitation = await db.CompanyInvitations.SingleAsync(x => x.CompanyId == company.Id);
            invitation.Status = InvitationStatus.Revoked;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PutAsJsonAsync(firstPath,
                new { nome = "Sala principal", ativo = false })).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.EspacosEmpresa.AnyAsync(x => x.Id == first.Id && !x.Ativo));
        Assert.True(await evidence.AuditEvents.AnyAsync(x => x.ActorId == ownerId &&
            x.ResourceId == first.Id && x.Action == "Espaco.Alterado"));
    }

    [Fact]
    public async Task ConcurrentSpaceReactivationAndCreationRespectCapacity()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Capacidade" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;
        var spacesPath = $"/api/v2/empresas/{company.Id}/espacos";
        var first = (await (await owner.PostAsJsonAsync(spacesPath, new { nome = "Sala 1" }))
            .Content.ReadFromJsonAsync<EspacoDto>())!;
        for (var i = 0; i < 4; i++)
            (await owner.PostAsJsonAsync(spacesPath, new { nome = $"Sala {i + 2}" }))
                .EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync($"{spacesPath}/{first.Id}",
            new { nome = first.Nome, ativo = false })).EnsureSuccessStatusCode();
        var responses = await Task.WhenAll(
            owner.PutAsJsonAsync($"{spacesPath}/{first.Id}", new { nome = first.Nome, ativo = true }),
            owner.PostAsJsonAsync(spacesPath, new { nome = "Sala 6" }));
        Assert.Single(responses, x => x.IsSuccessStatusCode);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        Assert.Equal(company.LimiteEspacos,
            await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == company.Id && x.Ativo));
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
        var diagnostics = new SafeApiErrorDiagnostics();
        await using var api = new TestApi(Fixture.ConnectionString, diagnostics.Register);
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
            var details = string.Join(" | ", outcomes) + " | diagnostics: " + diagnostics.Codes;
            Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Created) == 1, details);
            Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Conflict) == 1, details);
            await using var db = Fixture.CreateContext();
            Assert.Equal(5, await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == company.Id && x.Ativo));
        }
    }

    [Fact]
    public async Task DeadlockAtSpaceCommitReturnsConflictWithoutCreatingSpace()
    {
        await using var api = RejectCommit(new RejectSpaceCommit());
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
    public async Task DeadlockWhenRevokingPermissionPreservesTheOriginalGrant()
    {
        await using var api = RejectCommit(new RejectCompanyChangeCommit(catalog: false));
        var (owner, _) = await User(api);
        var (attendant, attendantId) = await User(api);
        using (owner)
        using (attendant)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Permissão" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var member = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = attendantId,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Ativo
            };
            await using (var db = Fixture.CreateContext())
            {
                db.VinculosEmpresa.Add(member);
                await db.SaveChangesAsync();
            }
            var response = await owner.PutAsJsonAsync(
                $"/api/v2/empresas/{company.Id}/vinculos/{member.Id}/funcoes/{FuncoesEmpresa.AgendaGerir}",
                new { conceder = false });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("CONCORRENCIA_REPETIR", (await response.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("codigo").GetString());
            await using var evidence = Fixture.CreateContext();
            Assert.False(await evidence.PermissoesVinculo.AnyAsync(x => x.VinculoId == member.Id));
            await using var scope = api.Services.CreateAsyncScope();
            Assert.True(await scope.ServiceProvider.GetRequiredService<CompanyService>()
                .HasPermissionAsync(attendantId, company.Id, FuncoesEmpresa.AgendaGerir, default));
        }
    }

    [Fact]
    public async Task DeadlockWhenChangingCatalogModePreservesTheOriginalMode()
    {
        await using var api = RejectCommit(new RejectCompanyChangeCommit(catalog: true));
        var (owner, _) = await User(api);
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Catálogo" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var response = await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/catalogo/configuracao",
                new { modoCatalogo = "PorProfissional" });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("CONCORRENCIA_REPETIR", (await response.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("codigo").GetString());
            await using var evidence = Fixture.CreateContext();
            Assert.Equal(ModoCatalogo.Centralizado,
                await evidence.Empresas.Where(x => x.Id == company.Id).Select(x => x.ModoCatalogo).SingleAsync());
        }
    }

    [Fact]
    public async Task UnexpectedSpaceDatabaseErrorLogsOnlySafeDiagnostics()
    {
        const string marker = "private-diagnostic-marker";
        var diagnostics = new SafeApiErrorDiagnostics();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                    .AddInterceptors(new RejectSpaceCommit("55P03", marker)).Options));
            diagnostics.Register(services);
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
            Assert.Contains("sqlstate=55P03", diagnostics.Codes);
            Assert.DoesNotContain(marker, diagnostics.Formatted);
            Assert.DoesNotContain(marker, body);
            await using var db = Fixture.CreateContext();
            Assert.False(await db.EspacosEmpresa.AnyAsync(x => x.EmpresaId == company.Id));
        }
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

    private sealed class RejectCompanyChangeCommit(bool catalog) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            var changed = catalog
                ? context.ChangeTracker.Entries<Empresa>().Any(x => x.Entity.ModoCatalogo == ModoCatalogo.PorProfissional)
                : context.ChangeTracker.Entries<PermissaoVinculo>().Any();
            if (changed)
                throw new PostgresException("Deadlock controlado", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);
            return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task RetirementRemovesFictitiousPrototypeRowsButKeepsIdentity()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
        await using var db = new AppDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20260909023653_AddOperationsState");
        var userId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var bookingId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AspNetUsers" ("Id", "Nome", "Papel", "UserName", "NormalizedUserName",
              "Email", "NormalizedEmail", "EmailConfirmed", "PhoneNumberConfirmed",
              "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ({userId}, 'Conta QA anterior', 'Atendente', 'old@example.test', 'OLD@EXAMPLE.TEST',
              'old@example.test', 'OLD@EXAMPLE.TEST', false, false, false, true, 0)
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Clientes" ("Id", "Nome", "Telefone")
            VALUES ({customerId}, 'Cliente QA antigo', '00000000000')
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Servicos" ("Id", "Nome", "DuracaoMinutos", "RequerPrestador")
            VALUES ({serviceId}, 'Consulta QA antiga', 30, false)
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Agendamentos" ("Id", "ClienteId", "ServicoId", "Data", "HoraInicio", "HoraFim", "Status")
            VALUES ({bookingId}, {customerId}, {serviceId}, DATE '2030-01-07', TIME '08:00', TIME '08:30', 'Agendado')
            """);

        await db.Database.MigrateAsync();

        Assert.True(await db.Users.AsNoTracking().AnyAsync(x => x.Id == userId && x.Email == "old@example.test"));
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('Agendamentos', 'Clientes', 'Prestadores', 'Servicos', 'ServicoDisponibilidades')
            """).SingleAsync());
        Assert.Empty(await db.Empresas.ToListAsync());
        Assert.Empty(await db.VinculosEmpresa.ToListAsync());
        Assert.Empty(await db.ContextCustomers.ToListAsync());
        Assert.Empty(await db.ContextServices.ToListAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }
}
