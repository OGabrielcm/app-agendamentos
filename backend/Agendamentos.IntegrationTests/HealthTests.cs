using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Agendamentos.IntegrationTests;

public sealed class HealthTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static WebApplicationFactory<Program> CreateApi(string connectionString) => new TestApi(connectionString);

    [Fact]
    public async Task ReportsReadyAfterMigrationAndProtectsDomainEndpoints()
    {
        await using var api = CreateApi(Fixture.ConnectionString);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal("Healthy", await client.GetStringAsync("/health/ready"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v2/particular/agendamentos")).StatusCode);
    }

    [Fact]
    public async Task ReportsNotReadyForEmptySchemaWithoutApplyingMigrationsAtStartup()
    {
        await using var api = CreateApi(await Fixture.CreateEmptyDatabaseAsync());
        using var client = api.CreateClient();
        var response = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task KeepsLivenessSeparateFromDatabaseAvailability()
    {
        await using var api = CreateApi("Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Timeout=1");
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
    }
}
