using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class CatalogTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("clientes")]
    [InlineData("prestadores")]
    [InlineData("servicos")]
    public async Task AnonymousAndProviderCannotManageCatalogs(string resource)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, _, provider) = await Fixture.SeedAsync();
        var (_, email, password) = await api.AccountAsync(PapelUsuario.Prestador, provider.Id);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/{resource}")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
        {
            var path = $"/api/{resource}" + (method == HttpMethod.Put || method == HttpMethod.Delete ? "/" + Guid.NewGuid() : "");
            using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(new { nome = "Teste" }) };
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        }
    }
    [Theory]
    [InlineData("clientes", """{"nome":"  Cliente  ","telefone":"123456"}""")]
    [InlineData("prestadores", """{"nome":"  Prestador  "}""")]
    [InlineData("servicos", """{"nome":"  Serviço  ","duracaoMinutos":30,"requerPrestador":false}""")]
    public async Task CrudReturnsLocationAndSupportsActivationAndDeletion(string resource, string body)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var response = await client.PostAsync($"/api/{resource}", new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.False(location.IsAbsoluteUri);
        var saved = await client.GetFromJsonAsync<JsonElement>(location);
        Assert.Equal(saved.GetProperty("nome").GetString()!.Trim(), saved.GetProperty("nome").GetString());
        Assert.True(saved.GetProperty("ativo").GetBoolean());
        var input = JsonSerializer.Deserialize<Dictionary<string, object>>(body)!;
        input["ativo"] = false;
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(location, input)).StatusCode);
        saved = await client.GetFromJsonAsync<JsonElement>(location);
        Assert.False(saved.GetProperty("ativo").GetBoolean());
        var active = await client.GetFromJsonAsync<JsonElement>($"/api/{resource}?ativo=true");
        Assert.DoesNotContain(active.EnumerateArray(), x => x.GetProperty("id").GetGuid() == saved.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(location)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(location)).StatusCode);
    }
    [Theory]
    [InlineData("clientes", """{"nome":" ","telefone":"123"}""")]
    [InlineData("clientes", """{"nome":"Teste"}""")]
    [InlineData("clientes", """{"nome":"Teste","telefone":"123","papel":"Atendente"}""")]
    [InlineData("servicos", """{"nome":"Teste","duracaoMinutos":0,"requerPrestador":false}""")]
    [InlineData("servicos", """{"nome":"Teste","duracaoMinutos":30,"preco":-1,"requerPrestador":false}""")]
    [InlineData("servicos", """{"nome":"Teste","duracaoMinutos":30,"preco":1.001,"requerPrestador":false}""")]
    public async Task InvalidAndExtraFieldsAreRejected(string resource, string body)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var result = await client.PostAsync($"/api/{resource}", new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.Equal("DADOS_INVALIDOS", (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }
    [Fact]
    public async Task FutureReservationsBlockDeactivationAndServiceChangesButNotNameOrPrice()
    {
        var (customer, service, provider) = await Fixture.SeedAsync();
        await using var db = Fixture.CreateContext();
        db.Agendamentos.Add(new Agendamento
        {
            ClienteId = customer.Id,
            ServicoId = service.Id,
            PrestadorId = provider.Id,
            Data = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
            HoraInicio = new(10, 0),
            HoraFim = new(10, 30)
        });
        await db.SaveChangesAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/clientes/{customer.Id}", new { nome = customer.Nome, telefone = customer.Telefone, ativo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/prestadores/{provider.Id}", new { nome = provider.Nome, ativo = false })).StatusCode);
        foreach (var body in new[] {
            new { nome = service.Nome, duracaoMinutos = 60, requerPrestador = false, ativo = true },
            new { nome = service.Nome, duracaoMinutos = 30, requerPrestador = true, ativo = true },
            new { nome = service.Nome, duracaoMinutos = 30, requerPrestador = false, ativo = false } })
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/servicos/{service.Id}", body)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/servicos/{service.Id}", new { nome = "Novo nome", duracaoMinutos = 30, preco = 10m, requerPrestador = false, ativo = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/clientes/{customer.Id}")).StatusCode);
    }
    [Fact]
    public async Task HistoryAndAccountLinksBlockDeletionAndPutRequiresActiveField()
    {
        var (customer, service, provider) = await Fixture.SeedAsync();
        await using var db = Fixture.CreateContext();
        db.Agendamentos.Add(new Agendamento { ClienteId = customer.Id, ServicoId = service.Id, Data = new(2020, 1, 1), HoraInicio = new(8, 0), HoraFim = new(8, 30), Status = StatusAgendamento.Cancelado });
        await db.SaveChangesAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        await api.AccountAsync(PapelUsuario.Prestador, provider.Id);
        using var client = await api.AttendantAsync();
        foreach (var route in new[] { $"clientes/{customer.Id}", $"servicos/{service.Id}", $"prestadores/{provider.Id}" })
            Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync("/api/" + route)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/clientes/{customer.Id}", new { nome = customer.Nome, telefone = customer.Telefone })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/clientes/{customer.Id}", new { nome = customer.Nome, telefone = customer.Telefone, ativo = false })).StatusCode);
    }
}
