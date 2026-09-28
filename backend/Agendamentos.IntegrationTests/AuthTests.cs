using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agendamentos.IntegrationTests;

public sealed class AuthTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task LoginRateLimitReturnsStandardError()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = api.CreateClient();
        for (var i = 0; i < 20; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/login", new { email = "invalid", senha = "x" })).StatusCode);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "invalid", senha = "x" });
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("TENTATIVAS_EXCEDIDAS", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task LoginNormalizesEmailAndDoesNotExposeHash()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (user, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = email.ToUpperInvariant(), senha = password });
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(password, body);
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        var json = JsonDocument.Parse(body).RootElement;
        var token = new JwtSecurityTokenHandler().ReadJwtToken(json.GetProperty("accessToken").GetString());
        Assert.Equal(user.Id.ToString(), token.Subject);
        Assert.Equal(TimeSpan.FromHours(4), token.ValidTo - token.ValidFrom);
        Assert.DoesNotContain(token.Claims, x => x.Type is "papel" or "prestadorId");
        Assert.Equal(user.Id.ToString(), json.GetProperty("usuario").GetProperty("id").GetString());
    }
    [Fact]
    public async Task InvalidAndUnknownCredentialsHaveSameResponseAndLockoutWorks()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        var unknown = await client.PostAsJsonAsync("/api/auth/login", new { email = "missing@example.test", senha = password });
        for (var i = 0; i < 5; i++)
        {
            var failed = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = "Wrong-password!123" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            Assert.Equal(await unknown.Content.ReadAsStringAsync(), await failed.Content.ReadAsStringAsync());
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, senha = password })).StatusCode);
    }
    [Theory]
    [InlineData("expired")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("key")]
    [InlineData("unsigned")]
    [InlineData("algorithm")]
    [InlineData("tampered")]
    public async Task RejectsInvalidTokens(string variant)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        var valid = await api.LoginAsync(client, email, password);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(valid).Claims
            .Where(x => x.Type is not ("aud" or "iss" or "exp" or "nbf"));
        var key = variant == "key" ? TestApi.Password() + TestApi.Password() : api.Key;
        var token = new JwtSecurityToken(variant == "issuer" ? "wrong" : TestApi.Issuer,
            variant == "audience" ? "wrong" : TestApi.Audience, claims,
            DateTime.UtcNow.AddHours(-2), variant == "expired" ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddHours(1),
            variant == "unsigned" ? null : new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                variant == "algorithm" ? SecurityAlgorithms.HmacSha512 : SecurityAlgorithms.HmacSha256));
        var encoded = new JwtSecurityTokenHandler().WriteToken(token);
        if (variant == "tampered")
        {
            var parts = encoded.Split('.');
            parts[2] = (parts[2][0] == 'A' ? "B" : "A") + parts[2][1..];
            encoded = string.Join('.', parts);
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", encoded);
        var response = await client.GetAsync("/api/v2/particular/clientes");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
        Assert.Equal("NAO_AUTENTICADO", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }
    [Fact]
    public async Task ProvisioningIsIdempotentAndPasswordResetRevokesToken()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (user, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        var oldToken = await api.LoginAsync(client, email, password);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var provisioner = scope.ServiceProvider.GetRequiredService<AccountProvisioner>();
            var existing = await provisioner.CreateAsync(email, "Conta teste",
                () => throw new InvalidOperationException("Não deveria solicitar senha"), CancellationToken.None);
            Assert.False(existing.Created);
            Assert.Equal(user.Id, existing.User.Id);
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            Assert.True(await manager.CheckPasswordAsync((await manager.FindByIdAsync(user.Id.ToString()))!, password));
            var newPassword = TestApi.Password();
            await provisioner.ResetPasswordAsync(email, () => Task.FromResult(newPassword));
            await api.LoginAsync(client, email, newPassword);
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", oldToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v2/particular/clientes")).StatusCode);
    }
    [Fact]
    public async Task ProvisioningRejectsInvalidEmailAndDivergentAccount()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        await using var scope = api.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<AccountProvisioner>();
        await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync("email-invalido", "Teste",
            () => Task.FromResult(TestApi.Password()), CancellationToken.None));
        var (_, email, _) = await api.AccountAsync();
        await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(email, "Nome diferente",
            () => Task.FromResult(TestApi.Password()), CancellationToken.None));
    }
}
