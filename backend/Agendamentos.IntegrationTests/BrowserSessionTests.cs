using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.DTOs;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class BrowserSessionTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private async Task<(HttpClient Client, LoginDto Login, string Email, string Password, string Cookie)> Browser(TestApi api, bool secure = false)
    {
        var (_, email, password) = await api.AccountAsync();
        var client = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(secure ? "https://localhost" : "http://localhost") });
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = password });
        response.EnsureSuccessStatusCode();
        var cookie = response.Headers.GetValues("Set-Cookie").Select(x => x.Split(';')[0]).Single(x => x.StartsWith("AgendaSession=") && x.Length > "AgendaSession=".Length);
        return (client, (await response.Content.ReadFromJsonAsync<LoginDto>())!, email, password, cookie);
    }

    [Fact]
    public async Task CookieSessionRestoresAccessWithoutExtendingAbsoluteExpiration()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, login, _, _, cookie) = await Browser(api);
        using (client)
        {
            var restoredResponse = await client.GetAsync("/api/auth/session");
            Assert.Equal(HttpStatusCode.OK, restoredResponse.StatusCode);
            Assert.Contains("no-store", restoredResponse.Headers.CacheControl!.ToString());
            var restored = (await restoredResponse.Content.ReadFromJsonAsync<LoginDto>())!;
            Assert.Equal(login.Usuario.Id, restored.Usuario.Id);
            Assert.True(Math.Abs((restored.ExpiresAt - login.ExpiresAt).TotalMilliseconds) < 1);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v2/particular/clientes")).StatusCode);
            await using var db = Fixture.CreateContext();
            var stored = await db.BrowserSessions.SingleAsync();
            Assert.Equal(AccountSecrets.Hash(cookie.Split('=')[1]), stored.TokenHash);
            Assert.NotEqual(cookie.Split('=')[1], stored.TokenHash);
        }
    }

    [Fact]
    public async Task ProductionCookieUsesHttpOnlySecureStrictAndApiPath()
    {
        await using var api = new TestApi(Fixture.ConnectionString, services => services.Configure<BrowserSessionOptions>(options => options.SecureCookie = true));
        var (_, email, password) = await api.AccountAsync();
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = password });
        response.EnsureSuccessStatusCode();
        var cookies = string.Join(";", response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookies, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LogoutRevokesBothCookieAndBrowserBearerToken()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, login, _, _, cookie) = await Browser(api);
        using (client)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
            using var replay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            replay.DefaultRequestHeaders.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/auth/session")).StatusCode);
            replay.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v2/particular/clientes")).StatusCode);
            await using var db = Fixture.CreateContext();
            Assert.NotNull((await db.BrowserSessions.SingleAsync()).RevokedAt);
        }
    }

    [Fact]
    public async Task ExpiredSessionCannotRestoreOrUseItsBearerToken()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, login, _, _, _) = await Browser(api);
        using (client)
        {
            await using var db = Fixture.CreateContext();
            await db.BrowserSessions.ExecuteUpdateAsync(set => set.SetProperty(x => x.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
            client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v2/particular/clientes")).StatusCode);
        }
    }

    [Fact]
    public async Task CookieMutationRequiresCustomHeaderAndTrustedOrigin()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, _, _, _, _) = await Browser(api);
        using (client)
        {
            client.DefaultRequestHeaders.Remove("X-Agenda-Request");
            var input = new { name = "CSRF controlado", email = "csrf@example.test", mobile = "00000000000" };
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v2/particular/clientes", input)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
            client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
            client.DefaultRequestHeaders.Add("Origin", "https://outro.example");
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v2/particular/clientes", input)).StatusCode);
            await using var db = Fixture.CreateContext();
            Assert.Equal(0, await db.ContextCustomers.CountAsync());
            Assert.Null((await db.BrowserSessions.SingleAsync()).RevokedAt);
            client.DefaultRequestHeaders.Remove("Origin");
            client.DefaultRequestHeaders.Add("Origin", "http://localhost");
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v2/particular/clientes", input)).StatusCode);
            Assert.Equal(1, await db.ContextCustomers.CountAsync());
        }
    }

    [Fact]
    public async Task PasswordChangeRevokesAllAccessAndAcceptsOnlyNewPassword()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, login, email, oldPassword, cookie) = await Browser(api);
        using (client)
        {
            var password = TestApi.Password();
            var response = await client.PutAsJsonAsync("/api/acesso/senha", new { senhaAtual = oldPassword, novaSenha = password });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            using var replay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            replay.DefaultRequestHeaders.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/auth/session")).StatusCode);
            replay.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v2/particular/clientes")).StatusCode);
            using var anonymous = api.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/auth/login", new { email, senha = oldPassword })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await anonymous.PostAsJsonAsync("/api/auth/login", new { email, senha = password })).StatusCode);
        }
    }
}
