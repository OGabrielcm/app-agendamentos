using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class TestApi(string connectionString, Action<IServiceCollection>? configure = null) : WebApplicationFactory<Program>
{
    public string Key { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    public const string Issuer = "integration-tests";
    public const string Audience = "integration-api";
    public static string Password() => "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Agenda:TimeZoneId", "Etc/UTC");
        builder.UseSetting("Session:SecureCookie", "false");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost");
        builder.UseSetting("Jwt:Key", Key);
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        if (configure is not null) builder.ConfigureServices(configure);
    }
    public async Task<(UserDto User, string Email, string Password)> AccountAsync(PapelUsuario role = PapelUsuario.Atendente, Guid? provider = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        var password = Password();
        var result = await scope.ServiceProvider.GetRequiredService<AccountProvisioner>()
            .CreateAsync(email, "Conta teste", role, provider, () => Task.FromResult(password), CancellationToken.None);
        return (result.User, email, password);
    }
    public async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = password });
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()!;
    }
    public async Task<HttpClient> AttendantAsync()
    {
        var (_, email, password) = await AccountAsync();
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(client, email, password));
        return client;
    }
}
