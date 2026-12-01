using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyModuleGuardTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly Dictionary<string, string> Disabled = new() { ["Companies:Enabled"] = "false" };

    private static readonly (HttpMethod Method, string Path)[] ReachableWhenEnabled =
    [
        (HttpMethod.Get, "/api/v2/empresas"),
        (HttpMethod.Get, "/API/V2/Empresas/"),
        (HttpMethod.Get, "/api/v2/convites-empresa/meus"),
        (HttpMethod.Get, $"/api/v2/administracao/empresas/{Guid.NewGuid()}/ciclos-pagos"),
        (HttpMethod.Get, "/api/v2/financeiro/avisos"),
        (HttpMethod.Get, "/api/v2/financeiro/meus-acordos")
    ];

    private static readonly (HttpMethod Method, string Path)[] Blocked =
    [
        .. ReachableWhenEnabled,
        (HttpMethod.Get, $"/api/v2/empresas/{Guid.NewGuid()}/agendamentos"),
        (HttpMethod.Put, $"/api/v2/financeiro/avisos/{Guid.NewGuid()}/lido")
    ];

    private static readonly Type[] CompanyWorkers = [typeof(MembershipExitWorker), typeof(CompanyBookingExceptionExpiryWorker)];

    [Fact]
    public async Task Disabled_module_answers_not_found_without_cache_for_every_company_prefix()
    {
        using var api = new TestApi(Fixture.ConnectionString, settings: Disabled);
        using var client = await api.AttendantAsync();
        foreach (var (method, path) in Blocked)
        {
            using var response = await client.SendAsync(new HttpRequestMessage(method, path));
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{method} {path}: {response.StatusCode}");
            Assert.True(response.Headers.CacheControl?.NoStore == true, $"{method} {path}");
        }
        using var create = await client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa bloqueada" });
        Assert.Equal(HttpStatusCode.NotFound, create.StatusCode);
        Assert.True(create.Headers.CacheControl?.NoStore);
        using var anonymous = api.CreateClient();
        using var anonymousCreate = await anonymous.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa bloqueada" });
        Assert.Equal(HttpStatusCode.NotFound, anonymousCreate.StatusCode);
        Assert.True(anonymousCreate.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Disabled_module_keeps_mvp_routes_and_segment_near_misses_outside_the_guard()
    {
        using var api = new TestApi(Fixture.ConnectionString, settings: Disabled);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v2/particular/direitos")).StatusCode);
        Assert.NotEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/v2/particular/agendamentos")).StatusCode);
        Assert.NotEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/v2/financeiro/resumo")).StatusCode);
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v2/particular/direitos")).StatusCode);
        foreach (var path in new[] { "/api/v2/empresasx", "/api/v2/convites-empresa-x" })
        {
            using var response = await anonymous.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Disabled_module_keeps_the_exit_worker_and_drops_the_exception_expiry_worker()
    {
        var registered = new List<Type>();
        using var api = new TestApi(Fixture.ConnectionString, Capture(registered), settings: Disabled);
        using var client = api.CreateClient();
        Assert.Equal([typeof(MembershipExitWorker)], registered);
        Assert.DoesNotContain(api.Services.GetServices<IHostedService>(), x => x is CompanyBookingExceptionExpiryWorker);
        Assert.False(api.Services.GetRequiredService<IOptions<CompanyModuleOptions>>().Value.Enabled);
        await using var scope = api.Services.CreateAsyncScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CompanyService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CompanyBookingService>());
    }

    [Fact]
    public async Task Enabled_module_registers_the_workers_and_lets_company_routes_through()
    {
        var registered = new List<Type>();
        using var api = new TestApi(Fixture.ConnectionString, Capture(registered));
        using var client = await api.AttendantAsync();
        Assert.Equal(CompanyWorkers.OrderBy(x => x.Name), registered.OrderBy(x => x.Name));
        using var create = await client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa liberada" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        foreach (var (method, path) in ReachableWhenEnabled)
        {
            using var response = await client.SendAsync(new HttpRequestMessage(method, path));
            Assert.True(response.StatusCode != HttpStatusCode.NotFound, $"{method} {path}: {response.StatusCode}");
        }
    }

    private static Action<IServiceCollection> Capture(List<Type> registered) => services =>
        registered.AddRange(services.Where(x => x.ServiceType == typeof(IHostedService) && x.ImplementationType is not null &&
            CompanyWorkers.Contains(x.ImplementationType)).Select(x => x.ImplementationType!));
}
