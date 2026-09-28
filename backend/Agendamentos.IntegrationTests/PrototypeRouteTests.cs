using System.Net;

namespace Agendamentos.IntegrationTests;

public sealed class PrototypeRouteTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("GET", "/api/clientes")]
    [InlineData("POST", "/api/clientes")]
    [InlineData("POST", "/api/agendamentos")]
    [InlineData("PUT", "/api/agendamentos/00000000-0000-0000-0000-000000000001/reagendar")]
    [InlineData("GET", "/api/prestadores")]
    [InlineData("POST", "/api/servicos")]
    [InlineData("GET", "/api/servicos/00000000-0000-0000-0000-000000000001/horarios-disponiveis")]
    [InlineData("POST", "/api/assistente/interpretar")]
    public async Task BusinessRoutesFromPrototypeAreNotMapped(string method, string path)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var account = await api.AttendantAsync();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await account.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
