using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Agendamentos.IntegrationTests;

public sealed class TestApi(string connectionString, Action<IServiceCollection>? configure = null, string? webRoot = null,
    IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    public string Key { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    public const string Issuer = "integration-tests";
    public const string Audience = "integration-api";
    public static string Password() => "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (webRoot is not null) builder.UseWebRoot(webRoot);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Agenda:TimeZoneId", "Etc/UTC");
        builder.UseSetting("Session:SecureCookie", "false");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost");
        builder.UseSetting("Jwt:Key", Key);
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("Companies:Enabled", "true");
        foreach (var (key, value) in settings ?? new Dictionary<string, string>()) builder.UseSetting(key, value);
        builder.ConfigureServices(services =>
        {
            // Os testes dirigem a fila explicitamente; o worker de produção não disputa o banco efêmero.
            var worker = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(LocalNotificationWorker));
            if (worker is not null) services.Remove(worker);
            var expiry = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(BookingProposalExpiryWorker));
            if (expiry is not null) services.Remove(expiry);
            configure?.Invoke(services);
            var exceptionExpiry = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(CompanyBookingExceptionExpiryWorker));
            if (exceptionExpiry is not null) services.Remove(exceptionExpiry);
            var exits = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(MembershipExitWorker));
            if (exits is not null) services.Remove(exits);
            var accountMessages = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(Agendamentos.Api.Accounts.AccountMessageWorker));
            if (accountMessages is not null) services.Remove(accountMessages);
            var signupCleanup = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(Agendamentos.Api.Accounts.SignupCleanupWorker));
            if (signupCleanup is not null) services.Remove(signupCleanup);
            var retention = services.SingleOrDefault(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(Agendamentos.Api.Accounts.AccountMessageRetentionWorker));
            if (retention is not null) services.Remove(retention);
        });
    }
    public async Task<(UserDto User, string Email, string Password)> AccountAsync(bool financeTrial = false)
    {
        await using var scope = Services.CreateAsyncScope();
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        var password = Password();
        var result = await scope.ServiceProvider.GetRequiredService<AccountProvisioner>()
            .CreateAsync(email, "Conta teste", () => Task.FromResult(password), CancellationToken.None);
        if (!financeTrial)
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(x => x.Id == result.User.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.CreatedAtUtc, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        return (result.User, email, password);
    }
    public async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = password });
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()!;
    }
    public async Task<HttpClient> AttendantAsync(bool financeTrial = false)
    {
        var (_, email, password) = await AccountAsync(financeTrial);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(client, email, password));
        return client;
    }
}
