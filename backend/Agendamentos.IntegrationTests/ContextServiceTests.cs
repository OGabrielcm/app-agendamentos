using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ContextServiceTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static object Service(string name, decimal price = 40m) =>
        new { name, durationMinutes = 45, price };

    [Fact]
    public async Task ReturningAttendantCannotEditHistoricallyOwnedProfessionalServiceWithoutCurrentGrant()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        var (user, email, password) = await api.AccountAsync();
        using var attendant = api.CreateClient();
        attendant.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(attendant, email, password));
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Retorno" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/catalogo/configuracao",
                new { modoCatalogo = "PorProfissional" })).EnsureSuccessStatusCode();
            var membership = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = user.Id,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Ativo
            };
            await using (var db = Fixture.CreateContext())
            {
                await db.Empresas.Where(x => x.Id == company.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.PilotoAtivo, true));
                db.VinculosEmpresa.Add(membership);
                await db.SaveChangesAsync();
            }
            var path = $"/api/v2/empresas/{company.Id}/servicos";
            var service = (await (await attendant.PostAsJsonAsync(path, Service("Serviço histórico")))
                .Content.ReadFromJsonAsync<ContextServiceDto>())!;
            var permission = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.CatalogoGerir}";
            (await owner.PutAsJsonAsync(permission, new { conceder = true })).EnsureSuccessStatusCode();
            await using (var db = Fixture.CreateContext())
                await db.VinculosEmpresa.Where(x => x.Id == membership.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
            var invitationResponse = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}",
                new { email, role = "Atendente", periods = Array.Empty<object>() });
            invitationResponse.EnsureSuccessStatusCode();
            var invitation = (await invitationResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
            (await attendant.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).EnsureSuccessStatusCode();
            int auditCount;
            await using (var db = Fixture.CreateContext())
            {
                var returned = await db.VinculosEmpresa.SingleAsync(x => x.Id == membership.Id);
                Assert.Equal(PapelVinculo.Atendente, returned.Papel);
                Assert.Equal(EstadoVinculo.Ativo, returned.Estado);
                Assert.Equal(invitation.Id, returned.AcceptedInvitationId);
                Assert.False(await db.PermissoesVinculo.AnyAsync(x => x.VinculoId == membership.Id));
                auditCount = await db.AuditEvents.CountAsync();
            }
            var update = new { name = "Edição indevida", durationMinutes = 60, price = 999m, active = false };
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PutAsJsonAsync($"{path}/{service.Id}", update)).StatusCode);
            Assert.False(Assert.Single((await attendant.GetFromJsonAsync<ContextServiceDto[]>(path))!).CanEdit);
            Assert.False((await attendant.GetFromJsonAsync<ContextServiceDto>($"{path}/{service.Id}"))!.CanEdit);
            var exportPath = $"/api/v2/empresas/{company.Id}/exportacao-operacional";
            var exported = (await owner.GetFromJsonAsync<JsonElement>(exportPath));
            Assert.Equal(user.Id, Assert.Single(exported.GetProperty("services").EnumerateArray())
                .GetProperty("professionalOwnerId").GetGuid());
            var exportedMembership = Assert.Single(exported.GetProperty("memberships").EnumerateArray());
            Assert.Equal("Atendente", exportedMembership.GetProperty("role").GetString());
            Assert.Equal("Ativo", exportedMembership.GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.NotFound, (await attendant.GetAsync(exportPath)).StatusCode);
            await using (var db = Fixture.CreateContext())
            {
                var unchanged = await db.ContextServices.SingleAsync(x => x.Id == service.Id);
                Assert.Equal(service.Name, unchanged.Name);
                Assert.Equal(service.Price, unchanged.Price);
                Assert.Equal(service.DurationMinutes, unchanged.DurationMinutes);
                Assert.True(unchanged.Active);
                Assert.Equal(auditCount, await db.AuditEvents.CountAsync());
            }
            (await owner.PutAsJsonAsync(permission, new { conceder = true })).EnsureSuccessStatusCode();
            Assert.True((await attendant.GetFromJsonAsync<ContextServiceDto>($"{path}/{service.Id}"))!.CanEdit);
            (await attendant.PutAsJsonAsync($"{path}/{service.Id}", update)).EnsureSuccessStatusCode();
            (await owner.PutAsJsonAsync(permission, new { conceder = false })).EnsureSuccessStatusCode();
            Assert.False((await attendant.GetFromJsonAsync<ContextServiceDto>($"{path}/{service.Id}"))!.CanEdit);
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PutAsJsonAsync($"{path}/{service.Id}", update)).StatusCode);
        }
    }

    [Fact]
    public async Task DeadlockWhenCreatingCompanyServiceDoesNotWrite()
    {
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                    .AddInterceptors(new RejectServiceCommit()).Options));
        });
        var (owner, _) = await User(api);
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Catálogo" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            await using (var db = Fixture.CreateContext())
                await db.Empresas.Where(x => x.Id == company.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));
            var response = await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos", Service("Corte"));
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("CONCORRENCIA_REPETIR", (await response.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("codigo").GetString());
            await using var evidence = Fixture.CreateContext();
            Assert.False(await evidence.ContextServices.AnyAsync(x => x.CompanyId == company.Id));
        }
    }

    private sealed class RejectServiceCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<ContextService>()
                .Any(x => x.Entity.CompanyId is not null) == true)
                throw new PostgresException("Deadlock controlado", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);
            return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task PersonalAndCentralCompanyCatalogsStaySeparate()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        var (outsider, _) = await User(api);
        var (attendant, attendantId) = await User(api);
        using (owner)
        using (outsider)
        using (attendant)
        {
            var personalResponse = await owner.PostAsJsonAsync("/api/v2/particular/servicos", Service("Particular"));
            Assert.Equal(HttpStatusCode.Created, personalResponse.StatusCode);
            var personal = (await personalResponse.Content.ReadFromJsonAsync<ContextServiceDto>())!;
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Salão" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var companyUrl = $"/api/v2/empresas/{company.Id}/servicos";
            Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(companyUrl, Service("Bloqueado"))).StatusCode);
            var membership = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = attendantId,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Ativo
            };
            await using (var db = Fixture.CreateContext())
            {
                await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));
                db.VinculosEmpresa.Add(membership);
                await db.SaveChangesAsync();
            }

            var businessResponse = await owner.PostAsJsonAsync(companyUrl, Service("Empresa"));
            Assert.Equal(HttpStatusCode.Created, businessResponse.StatusCode);
            var business = (await businessResponse.Content.ReadFromJsonAsync<ContextServiceDto>())!;
            Assert.Null(business.ProfessionalOwnerId);
            Assert.Equal(business.Id, Assert.Single((await attendant.GetFromJsonAsync<ContextServiceDto[]>(companyUrl))!).Id);
            Assert.Equal(HttpStatusCode.NotFound, (await attendant.PostAsJsonAsync(companyUrl, Service("Sem delegação"))).StatusCode);
            var permissionUrl = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.CatalogoGerir}";
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = true })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Created, (await attendant.PostAsJsonAsync(companyUrl, Service("Delegado"))).StatusCode);
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = false })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound, (await attendant.PostAsJsonAsync(companyUrl, Service("Revogado"))).StatusCode);
            Assert.Equal(personal.Id, Assert.Single((await owner.GetFromJsonAsync<ContextServiceDto[]>("/api/v2/particular/servicos"))!).Id);
            Assert.Equal(2, (await owner.GetFromJsonAsync<ContextServiceDto[]>(companyUrl))!.Length);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/servicos")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v2/particular/servicos/{business.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{companyUrl}/{personal.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"{companyUrl}/{business.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v2/particular/servicos/{personal.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict,
                (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/catalogo/configuracao",
                    new { modoCatalogo = "PorProfissional" })).StatusCode);

            await using var evidence = Fixture.CreateContext();
            Assert.True(await evidence.ContextServices.AnyAsync(x => x.Id == personal.Id && x.PersonalOwnerId == ownerId && x.CompanyId == null));
            Assert.True(await evidence.ContextServices.AnyAsync(x => x.Id == business.Id && x.CompanyId == company.Id && x.PersonalOwnerId == null));
        }
    }

    [Fact]
    public async Task IndividualCompanyCatalogGivesProfessionalsTheirOwnServicesAndAttendantReadAccess()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        var (first, firstId) = await User(api);
        var (second, secondId) = await User(api);
        var (attendant, attendantId) = await User(api);
        using (owner)
        using (first)
        using (second)
        using (attendant)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Barbearia" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var modeUrl = $"/api/v2/empresas/{company.Id}/catalogo/configuracao";
            Assert.Equal(HttpStatusCode.OK,
                (await owner.PutAsJsonAsync(modeUrl, new { modoCatalogo = "PorProfissional" })).StatusCode);
            var firstMember = new VinculoEmpresa { EmpresaId = company.Id, UsuarioId = firstId, Papel = PapelVinculo.Profissional, Estado = EstadoVinculo.Ativo };
            var secondMember = new VinculoEmpresa { EmpresaId = company.Id, UsuarioId = secondId, Papel = PapelVinculo.Profissional, Estado = EstadoVinculo.Ativo };
            var attendantMember = new VinculoEmpresa { EmpresaId = company.Id, UsuarioId = attendantId, Papel = PapelVinculo.Atendente, Estado = EstadoVinculo.Ativo };
            await using (var db = Fixture.CreateContext())
            {
                await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));
                db.VinculosEmpresa.AddRange(firstMember, secondMember, attendantMember);
                await db.SaveChangesAsync();
            }
            var url = $"/api/v2/empresas/{company.Id}/servicos";
            Assert.Equal(HttpStatusCode.NotFound, (await attendant.PostAsJsonAsync(url, Service("Sem permissão"))).StatusCode);
            var firstResponse = await first.PostAsJsonAsync(url, Service("Corte"));
            var firstService = (await firstResponse.Content.ReadFromJsonAsync<ContextServiceDto>())!;
            var secondResponse = await second.PostAsJsonAsync(url, Service("Barba"));
            var secondService = (await secondResponse.Content.ReadFromJsonAsync<ContextServiceDto>())!;
            Assert.Equal(firstId, firstService.ProfessionalOwnerId);
            Assert.Equal(secondId, secondService.ProfessionalOwnerId);
            Assert.Single((await first.GetFromJsonAsync<ContextServiceDto[]>(url))!);
            Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync($"{url}/{secondService.Id}")).StatusCode);
            Assert.Equal(2, (await owner.GetFromJsonAsync<ContextServiceDto[]>(url))!.Length);
            Assert.Equal(2, (await attendant.GetFromJsonAsync<ContextServiceDto[]>(url))!.Length);
            Assert.Equal(HttpStatusCode.NotFound,
                (await first.PutAsJsonAsync($"{url}/{secondService.Id}",
                    new { name = "Invasão", durationMinutes = 45, price = 40, active = true })).StatusCode);
            var agendaPermissionUrl = $"/api/v2/empresas/{company.Id}/vinculos/{firstMember.Id}/funcoes/{FuncoesEmpresa.AgendaGerir}";
            (await owner.PutAsJsonAsync(agendaPermissionUrl, new { conceder = true })).EnsureSuccessStatusCode();
            Assert.Equal(2, (await first.GetFromJsonAsync<ContextServiceDto[]>(url))!.Length);
            Assert.Equal(HttpStatusCode.NotFound,
                (await first.PutAsJsonAsync($"{url}/{secondService.Id}",
                    new { name = "Sem edição", durationMinutes = 45, price = 40, active = true })).StatusCode);
            (await owner.PutAsJsonAsync(agendaPermissionUrl, new { conceder = false })).EnsureSuccessStatusCode();
            Assert.Single((await first.GetFromJsonAsync<ContextServiceDto[]>(url))!);
            Assert.Equal(HttpStatusCode.OK,
                (await first.PutAsJsonAsync($"{url}/{firstService.Id}",
                    new { name = "Novo corte", durationMinutes = 50, price = 45, active = true })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PutAsJsonAsync($"{url}/{firstService.Id}",
                    new { name = "Alterado", durationMinutes = 45, price = 40, active = true })).StatusCode);
            var permissionUrl = $"/api/v2/empresas/{company.Id}/vinculos/{attendantMember.Id}/funcoes/{FuncoesEmpresa.CatalogoGerir}";
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = true })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.OK,
                (await attendant.PutAsJsonAsync($"{url}/{firstService.Id}",
                    new { name = "Preço corrigido", durationMinutes = 45, price = 50, active = true })).StatusCode);
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = false })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PutAsJsonAsync($"{url}/{firstService.Id}",
                    new { name = "Outra alteração", durationMinutes = 45, price = 60, active = true })).StatusCode);
        }
    }

    [Fact]
    public async Task InputAndCompanyContextMustBeValid()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using (owner)
        {
            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.PostAsJsonAsync("/api/v2/particular/servicos", Service("Preço inválido", 3.145m))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.PostAsJsonAsync("/api/v2/particular/servicos", new { name = "Sem duração", durationMinutes = 0, price = 10 })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.PostAsJsonAsync("/api/v2/particular/servicos", new { name = "Sem preço", durationMinutes = 45 })).StatusCode);
            var first = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Primeira" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var second = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Segunda" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            await using (var db = Fixture.CreateContext())
                await db.Empresas.Where(x => x.Id == first.Id || x.Id == second.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));
            var firstUrl = $"/api/v2/empresas/{first.Id}/servicos";
            var secondUrl = $"/api/v2/empresas/{second.Id}/servicos";
            var service = (await (await owner.PostAsJsonAsync(firstUrl, Service("Primeiro")))
                .Content.ReadFromJsonAsync<ContextServiceDto>())!;
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{secondUrl}/{service.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await owner.PutAsJsonAsync($"{secondUrl}/{service.Id}",
                    new { name = "Invasão", durationMinutes = 45, price = 40, active = true })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.PutAsJsonAsync($"/api/v2/empresas/{second.Id}/catalogo/configuracao",
                    new { modoCatalogo = "Inexistente" })).StatusCode);
        }
    }

    [Fact]
    public async Task DatabaseRejectsServiceWithTwoContexts()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        using (owner)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            await using var db = Fixture.CreateContext();
            db.ContextServices.Add(new ContextService
            {
                PersonalOwnerId = ownerId,
                CompanyId = company.Id,
                Name = "Inválido",
                DurationMinutes = 30,
                Price = 10
            });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("CK_ServicoContextual_Dono", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        }
    }
}
