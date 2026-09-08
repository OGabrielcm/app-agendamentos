using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Agendamentos.IntegrationTests;

public sealed class HealthTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static WebApplicationFactory<Program> CreateApi(string connectionString) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", connectionString);
            builder.UseSetting("Agenda:TimeZoneId", "Etc/UTC");
        });

    [Fact]
    public async Task ReportsReadyAfterMigrationAndDoesNotExposeDomainEndpoints()
    {
        await using var api = CreateApi(fixture.ConnectionString);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal("Healthy", await client.GetStringAsync("/health/ready"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/agendamentos")).StatusCode);
    }

    [Fact]
    public async Task ReportsNotReadyForEmptySchemaWithoutApplyingMigrationsAtStartup()
    {
        await using var api = CreateApi(await fixture.CreateEmptyDatabaseAsync());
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
