using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Agendamentos.IntegrationTests;

public sealed class CorsTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Origin = "https://frontend.example.test";
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreflightAllowsOnlyConfiguredOrigin(bool trusted)
    {
        await using var api = new TestApi(Fixture.ConnectionString).WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", Origin));
        using var client = api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/clientes");
        request.Headers.Add("Origin", trusted ? Origin : "https://untrusted.example.test");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(trusted, response.Headers.Contains("Access-Control-Allow-Origin"));
        if (trusted) Assert.Equal(Origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }
    [Fact]
    public async Task AuthenticationErrorIsReadableByTrustedFrontend()
    {
        await using var api = new TestApi(Fixture.ConnectionString).WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", Origin));
        using var client = api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/clientes");
        request.Headers.Add("Origin", Origin);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(Origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }
    [Theory]
    [InlineData("*")]
    [InlineData("http://untrusted.example.test")]
    [InlineData("https://frontend.example.test/path")]
    public async Task StartupRejectsUnsafeOriginConfiguration(string origin)
    {
        await using var api = new TestApi(Fixture.ConnectionString).WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", origin));
        Assert.Throws<InvalidOperationException>(() => api.CreateClient());
    }
}
