using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class ContextCustomerTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static object Customer(string name) => new { name, email = "cliente@example.test", mobile = "85999999999" };

    [Fact]
    public async Task PersonalAndCompanyCustomersNeverCrossContextsOrLegacyRoutes()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        var (outsider, _) = await User(api);
        using (owner)
        using (outsider)
        {
            var personalResponse = await owner.PostAsJsonAsync("/api/v2/particular/clientes", Customer("Cliente particular"));
            Assert.Equal(HttpStatusCode.Created, personalResponse.StatusCode);
            var personal = (await personalResponse.Content.ReadFromJsonAsync<ContextCustomerDto>())!;
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa A" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;

            Assert.Equal(HttpStatusCode.Conflict,
                (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes", Customer("Bloqueado"))).StatusCode);
            await using (var db = Fixture.CreateContext())
                await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));

            var companyResponse = await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes", Customer("Cliente empresa"));
            Assert.Equal(HttpStatusCode.Created, companyResponse.StatusCode);
            var business = (await companyResponse.Content.ReadFromJsonAsync<ContextCustomerDto>())!;

            Assert.Equal(personal.Id, Assert.Single((await owner.GetFromJsonAsync<ContextCustomerDto[]>("/api/v2/particular/clientes"))!).Id);
            Assert.Equal(business.Id, Assert.Single((await owner.GetFromJsonAsync<ContextCustomerDto[]>($"/api/v2/empresas/{company.Id}/clientes"))!).Id);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/clientes")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v2/particular/clientes/{business.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v2/empresas/{company.Id}/clientes/{personal.Id}")).StatusCode);
            Assert.Empty((await outsider.GetFromJsonAsync<ContextCustomerDto[]>("/api/v2/particular/clientes"))!);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v2/particular/clientes/{personal.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v2/empresas/{company.Id}/clientes/{business.Id}")).StatusCode);

            await using var evidence = Fixture.CreateContext();
            Assert.True(await evidence.ContextCustomers.AnyAsync(x => x.Id == personal.Id && x.PersonalOwnerId == ownerId && x.CompanyId == null));
            Assert.True(await evidence.ContextCustomers.AnyAsync(x => x.Id == business.Id && x.CompanyId == company.Id && x.PersonalOwnerId == null));
            Assert.Equal(2, await evidence.AuditEvents.CountAsync(x => x.ActorId == ownerId && x.Action == "ClienteContextual.Criado"));
        }
    }

    [Fact]
    public async Task RevokingCustomerManagementAlsoStopsAttendantFromCreatingCustomers()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        var (attendant, attendantId) = await User(api);
        using (owner)
        using (attendant)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa A" }))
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
                await db.Empresas.Where(x => x.Id == company.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));
                db.VinculosEmpresa.Add(membership);
                await db.SaveChangesAsync();
            }
            var customersUrl = $"/api/v2/empresas/{company.Id}/clientes";
            Assert.Equal(HttpStatusCode.Created,
                (await attendant.PostAsJsonAsync(customersUrl, Customer("Antes da revogação"))).StatusCode);
            var permissionUrl = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.ClientesGerir}";
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = false })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound,
                (await attendant.PostAsJsonAsync(customersUrl, Customer("Durante a revogação"))).StatusCode);
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = true })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Created,
                (await attendant.PostAsJsonAsync(customersUrl, Customer("Depois da restauração"))).StatusCode);
            await using var evidence = Fixture.CreateContext();
            Assert.Equal(2, await evidence.ContextCustomers.CountAsync(x => x.CompanyId == company.Id));
        }
    }

    [Fact]
    public async Task ProfessionalSeesOnlyOwnCustomersAndCanReceiveAdditionalAccess()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        var (professional, professionalId) = await User(api);
        using (owner)
        using (professional)
        {
            var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa A" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var membership = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = professionalId,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Ativo
            };
            await using (var db = Fixture.CreateContext())
            {
                await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));
                db.VinculosEmpresa.Add(membership);
                await db.SaveChangesAsync();
            }
            var baseUrl = $"/api/v2/empresas/{company.Id}/clientes";
            var ownerCustomer = (await (await owner.PostAsJsonAsync(baseUrl, Customer("Cliente do dono")))
                .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
            var unrelatedCustomer = (await (await owner.PostAsJsonAsync(baseUrl, Customer("Cliente sem atendimento")))
                .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
            var ownCustomer = (await (await professional.PostAsJsonAsync(baseUrl, Customer("Cliente do profissional")))
                .Content.ReadFromJsonAsync<ContextCustomerDto>())!;

            Assert.Equal(ownCustomer.Id, Assert.Single((await professional.GetFromJsonAsync<ContextCustomerDto[]>(baseUrl))!).Id);
            Assert.Equal(HttpStatusCode.NotFound, (await professional.GetAsync($"{baseUrl}/{ownerCustomer.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await professional.PutAsJsonAsync($"{baseUrl}/{ownCustomer.Id}", new
                {
                    name = "Alterado",
                    email = "cliente@example.test",
                    mobile = "85999999999",
                    active = true
                })).StatusCode);

            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
            var start = date.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc);
            await using (var db = Fixture.CreateContext())
            {
                var space = new EspacoEmpresa { EmpresaId = company.Id, Nome = "Cadeira" };
                var service = new ContextService
                {
                    CompanyId = company.Id,
                    Name = "Serviço",
                    DurationMinutes = 30,
                    Price = 50m
                };
                db.AddRange(space, service);
                db.ContextBookings.Add(new ContextBooking
                {
                    CompanyId = company.Id,
                    ProfessionalId = professionalId,
                    SpaceId = space.Id,
                    CustomerId = ownerCustomer.Id,
                    ServiceId = service.Id,
                    ServiceName = service.Name,
                    DurationMinutes = 30,
                    Price = 50m,
                    Date = date,
                    StartTime = new TimeOnly(10, 0),
                    EndTime = new TimeOnly(10, 30),
                    StartsAtUtc = start,
                    EndsAtUtc = start.AddMinutes(30),
                    CreatedAtUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }
            var ownCustomers = (await professional.GetFromJsonAsync<ContextCustomerDto[]>(baseUrl))!;
            Assert.Equal(2, ownCustomers.Length);
            Assert.Contains(ownCustomers, x => x.Id == ownerCustomer.Id);
            Assert.Equal(ownerCustomer.Id,
                (await professional.GetFromJsonAsync<ContextCustomerDto>($"{baseUrl}/{ownerCustomer.Id}"))!.Id);
            Assert.Equal(HttpStatusCode.NotFound,
                (await professional.GetAsync($"{baseUrl}/{unrelatedCustomer.Id}")).StatusCode);

            var permissionUrl = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.ClientesGerir}";
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = true })).EnsureSuccessStatusCode();
            Assert.Equal(3, (await professional.GetFromJsonAsync<ContextCustomerDto[]>(baseUrl))!.Length);
            var updated = await professional.PutAsJsonAsync($"{baseUrl}/{ownCustomer.Id}", new
            {
                name = "Corrigido",
                email = "novo@example.test",
                mobile = "85999999999",
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            (await owner.PutAsJsonAsync(permissionUrl, new { conceder = false })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound,
                (await professional.GetAsync($"{baseUrl}/{unrelatedCustomer.Id}")).StatusCode);
        }
    }

    [Fact]
    public async Task InvalidInputCannotCreateCustomerAndOtherCompanyIdDoesNotAuthorizeAccess()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using (owner)
        {
            var first = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Primeira" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            var second = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Segunda" }))
                .Content.ReadFromJsonAsync<EmpresaDto>())!;
            await using (var db = Fixture.CreateContext())
                await db.Empresas.ExecuteUpdateAsync(set => set.SetProperty(x => x.AssinaturaAtiva, true));

            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.PostAsJsonAsync("/api/v2/particular/clientes", new { name = "Sem email", mobile = "85999999999" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.PostAsJsonAsync("/api/v2/particular/clientes", new { name = "Inválido", email = "não-é-email", mobile = "85999999999" })).StatusCode);
            var response = await owner.PostAsJsonAsync($"/api/v2/empresas/{first.Id}/clientes", Customer("Cliente A"));
            var customer = (await response.Content.ReadFromJsonAsync<ContextCustomerDto>())!;
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v2/empresas/{second.Id}/clientes/{customer.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await owner.PutAsJsonAsync($"/api/v2/empresas/{second.Id}/clientes/{customer.Id}", new
                {
                    name = "Invasão",
                    email = "cliente@example.test",
                    mobile = "85999999999",
                    active = true
                })).StatusCode);
        }
    }
}
