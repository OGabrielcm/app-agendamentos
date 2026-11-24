using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class AccountVerificationRecoveryTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset InitialTime =
        DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    [Fact]
    public async Task RecoveryResponseIsByteIdenticalForEveryEligibilityStateAndOnlyVerifiedAccountGetsJob()
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(clock, transport);
        var blocked = await CreateAccountAsync(api, confirmed: true, enabled: false);
        var pending = await CreateAccountAsync(api, pending: true);
        var unverified = await CreateAccountAsync(api);
        var verified = await CreateAccountAsync(api, confirmed: true);
        var addresses = new[]
        {
            $"unknown-{Guid.NewGuid():N}@synthetic.invalid",
            blocked.Email,
            pending.Email,
            unverified.Email,
            verified.Email
        };
        var snapshots = new List<ResponseSnapshot>();
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        foreach (var email in addresses)
        {
            using var response = await RecoverAsync(client, email);
            snapshots.Add(await SnapshotAsync(response));
        }

        Assert.All(snapshots, snapshot => Assert.Equal(HttpStatusCode.Accepted, snapshot.StatusCode));
        foreach (var snapshot in snapshots.Skip(1))
        {
            Assert.Equal(snapshots[0].Body, snapshot.Body);
            Assert.Equal(snapshots[0].Headers, snapshot.Headers);
        }

        await using var db = Fixture.CreateContext();
        var job = Assert.Single(await db.Set<AccountMessageJob>().AsNoTracking().ToListAsync());
        Assert.Equal(verified.Id, job.UserId);
        Assert.Equal(AccountMessageKind.RecuperacaoSenha, job.Kind);
        Assert.Equal(AccountMessageStatus.Queued, job.Status);
        Assert.Empty(transport.Messages);
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "RecuperacaoSolicitada"));
        Assert.Equal(verified.Id, (await db.AuditEvents.SingleAsync(x => x.Action == "RecuperacaoSolicitada")).ResourceId);
        Assert.Null((await db.AuditEvents.SingleAsync(x => x.Action == "RecuperacaoSolicitada")).ActorId);
    }

    [Fact]
    public async Task RecoveryRateLimitIsPerInstanceAndIgnoresUntrustedForwardedFor()
    {
        var clock = new MutableClock(InitialTime);
        var firstTransport = new MemoryEmailTransport();
        await using var firstApi = CreateApi(clock, firstTransport);
        using var firstClient = firstApi.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        for (var i = 0; i < 5; i++)
        {
            using var response = await RecoverAsync(firstClient, $"limited-{i}-{Guid.NewGuid():N}@synthetic.invalid");
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        using var sixth = await RecoverAsync(firstClient, $"limited-sixth-{Guid.NewGuid():N}@synthetic.invalid", "198.51.100.1");
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.True(int.TryParse(sixth.Headers.RetryAfter?.ToString(), out var retryAfter));
        Assert.True(retryAfter >= 1);

        using var seventh = await RecoverAsync(firstClient, $"limited-seventh-{Guid.NewGuid():N}@synthetic.invalid", "203.0.113.250");
        Assert.Equal(HttpStatusCode.TooManyRequests, seventh.StatusCode);

        var secondTransport = new MemoryEmailTransport();
        await using var secondApi = CreateApi(clock, secondTransport);
        using var secondClient = secondApi.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var otherInstance = await RecoverAsync(secondClient, $"other-instance-{Guid.NewGuid():N}@synthetic.invalid");
        Assert.Equal(HttpStatusCode.Accepted, otherInstance.StatusCode);
    }

    [Fact]
    public async Task VerificationExpiresAfterTwentyFourHoursIsSingleUseAndPreservesJwtAndCookieSessions()
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(clock, transport);
        var account = await CreateAccountAsync(api);
        var originalStamp = await SecurityStampAsync(account.Id);
        var jwt = await LoginAsync(api, account);
        var (browserLogin, cookie) = await LoginBrowserAsync(api, account);

        using var authenticated = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        authenticated.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.AccessToken);
        using var request = await authenticated.PostAsync("/api/acesso/solicitar-verificacao-email", null);
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
        Assert.Empty(transport.Messages);

        Assert.Equal(1, await DispatchAsync(api));
        var message = Assert.Single(transport.Messages);
        var token = ExtractToken(message.Body);
        var hash = AccountSecrets.Hash(token);
        await using (var db = Fixture.CreateContext())
        {
            var link = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == hash);
            Assert.Equal("verificacao", link.Purpose);
            Assert.Equal(clock.GetUtcNow().UtcDateTime.AddHours(24), link.ExpiresAt);
            Assert.Null(link.UsedAt);
        }

        using var anonymous = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var verify = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token });
        Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);
        using var repeated = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token });
        Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);

        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == account.Id);
            var link = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == hash);
            Assert.True(user.EmailConfirmed);
            Assert.Equal(originalStamp, user.SecurityStamp);
            Assert.NotNull(link.UsedAt);
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "EmailVerificado" && x.ResourceId == account.Id));
        }

        using var jwtReplay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        jwtReplay.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await jwtReplay.GetAsync("/api/v2/particular/clientes")).StatusCode);
        using var browserBearerReplay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        browserBearerReplay.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", browserLogin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await browserBearerReplay.GetAsync("/api/v2/particular/clientes")).StatusCode);
        using var cookieReplay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        cookieReplay.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.OK, (await cookieReplay.GetAsync("/api/auth/session")).StatusCode);

        clock.Advance(TimeSpan.FromHours(24));
        using var secondRequest = await authenticated.PostAsync("/api/acesso/solicitar-verificacao-email", null);
        Assert.Equal(HttpStatusCode.Accepted, secondRequest.StatusCode);
        Assert.Equal(1, await DispatchAsync(api));
        var expiredToken = ExtractToken(transport.Messages.Last().Body);
        clock.Advance(TimeSpan.FromHours(24));
        using var expired = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token = expiredToken });
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
        await using var expiryDb = Fixture.CreateContext();
        var expiredLink = await expiryDb.AccountLinks.SingleAsync(x => x.TokenHash == AccountSecrets.Hash(expiredToken));
        Assert.Null(expiredLink.UsedAt);
        Assert.True(await expiryDb.Users.Where(x => x.Id == account.Id).Select(x => x.EmailConfirmed).SingleAsync());
        Assert.Equal(1, await expiryDb.AuditEvents.CountAsync(x => x.Action == "EmailVerificado" && x.ResourceId == account.Id));
    }

    [Fact]
    public async Task VerificationRejectsEveryOtherPurposeWithoutConsumingItsLink()
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(clock, transport);
        var inviter = await CreateAccountAsync(api);
        var invited = await CreateAccountAsync(api, pending: true);
        var companyInvitee = await CreateAccountAsync(api, pending: true);
        var recovery = await CreateAccountAsync(api, confirmed: true);
        var unknown = await CreateAccountAsync(api);
        var links = await SeedCrossPurposeLinksAsync(clock, inviter, invited, companyInvitee, recovery, unknown);
        using var anonymous = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var responses = new List<ResponseSnapshot>();

        foreach (var link in links)
        {
            using var response = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token = link.Token });
            responses.Add(await SnapshotAsync(response));
        }

        Assert.All(responses, snapshot => Assert.Equal(HttpStatusCode.BadRequest, snapshot.StatusCode));
        foreach (var response in responses.Skip(1))
        {
            Assert.Equal(responses[0].Body, response.Body);
            Assert.Equal(responses[0].Headers, response.Headers);
        }

        await using var db = Fixture.CreateContext();
        foreach (var entry in links)
        {
            var stored = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == AccountSecrets.Hash(entry.Token));
            Assert.Null(stored.UsedAt);
            Assert.Equal(entry.Purpose, stored.Purpose);
        }
        Assert.False(await db.Users.Where(x => x.Id == invited.Id).Select(x => x.EmailConfirmed).SingleAsync());
        Assert.False(await db.Users.Where(x => x.Id == companyInvitee.Id).Select(x => x.EmailConfirmed).SingleAsync());
        Assert.True(await db.Users.Where(x => x.Id == recovery.Id).Select(x => x.EmailConfirmed).SingleAsync());
        Assert.False(await db.Users.Where(x => x.Id == unknown.Id).Select(x => x.EmailConfirmed).SingleAsync());
        Assert.Equal(0, await db.AuditEvents.CountAsync(x => x.Action == "EmailVerificado"));
    }

    [Theory]
    [InlineData("blocked")]
    [InlineData("pending")]
    [InlineData("old-stamp")]
    [InlineData("used")]
    [InlineData("expired")]
    public async Task VerificationRejectsInvalidLinkStateWithoutChangingConfirmationOrLink(string invalidation)
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(clock, transport);
        var account = await CreateAccountAsync(api, enabled: invalidation != "blocked", pending: invalidation == "pending");
        var token = AccountSecrets.Create();
        DateTime? usedAt = invalidation == "used" ? clock.GetUtcNow().UtcDateTime.AddMinutes(-1) : null;
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Id == account.Id);
            db.AccountLinks.Add(new AccountLink
            {
                UserId = account.Id,
                TokenHash = AccountSecrets.Hash(token)!,
                SecurityStamp = invalidation == "old-stamp" ? AccountSecrets.Create() : user.SecurityStamp!,
                Purpose = "verificacao",
                ExpiresAt = invalidation == "expired" ? clock.GetUtcNow().UtcDateTime : clock.GetUtcNow().UtcDateTime.AddHours(24),
                UsedAt = usedAt
            });
            await db.SaveChangesAsync();
        }

        using var anonymous = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var response = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var verification = Fixture.CreateContext();
        var storedUser = await verification.Users.AsNoTracking().SingleAsync(x => x.Id == account.Id);
        var storedLink = await verification.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == AccountSecrets.Hash(token));
        Assert.False(storedUser.EmailConfirmed);
        Assert.Equal(usedAt, storedLink.UsedAt);
        Assert.Equal(0, await verification.AuditEvents.CountAsync(x => x.Action == "EmailVerificado" && x.ResourceId == account.Id));
    }

    [Fact]
    public async Task RecoveryPasswordFailureLeavesLinkUsableThenSuccessRevokesSessionsAndQueuesAlert()
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(clock, transport);
        var account = await CreateAccountAsync(api, confirmed: true);
        var jwt = await LoginAsync(api, account);
        var (browserLogin, cookie) = await LoginBrowserAsync(api, account);
        await SetLockoutAsync(account.Id, 4, clock.GetUtcNow().AddMinutes(15).UtcDateTime);

        using var anonymous = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = await RecoverAsync(anonymous, account.Email);
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
        Assert.Empty(transport.Messages);
        Assert.Equal(1, await DispatchAsync(api));
        var recoveryToken = ExtractToken(Assert.Single(transport.Messages).Body);
        var recoveryHash = AccountSecrets.Hash(recoveryToken);
        var newPassword = TestApi.Password();
        await using (var db = Fixture.CreateContext())
        {
            var link = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == recoveryHash);
            Assert.Equal("recuperacao", link.Purpose);
            Assert.Equal(clock.GetUtcNow().UtcDateTime.AddMinutes(30), link.ExpiresAt);
            Assert.Null(link.UsedAt);
        }

        using var weakPassword = await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = recoveryToken, senha = "weak" });
        Assert.Equal(HttpStatusCode.BadRequest, weakPassword.StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            Assert.Null((await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == recoveryHash)).UsedAt);
            Assert.Equal(0, await db.Set<AccountMessageJob>().CountAsync(x => x.UserId == account.Id && x.Kind == AccountMessageKind.SenhaAlterada));
            Assert.Equal(0, await db.AuditEvents.CountAsync(x => x.Action == "AcessoDefinido" && x.ResourceId == account.Id));
        }

        using var accepted = await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = recoveryToken, senha = newPassword });
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        using var repeated = await anonymous.PostAsJsonAsync("/api/acesso/definir-senha", new { token = recoveryToken, senha = newPassword });
        Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == account.Id);
            Assert.Equal(0, user.AccessFailedCount);
            Assert.Null(user.LockoutEnd);
            Assert.NotNull((await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == recoveryHash)).UsedAt);
            Assert.Single(await db.Set<AccountMessageJob>().Where(x => x.UserId == account.Id && x.Kind == AccountMessageKind.SenhaAlterada).ToListAsync());
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "AcessoDefinido" && x.ResourceId == account.Id));
        }

        using var jwtReplay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        jwtReplay.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await jwtReplay.GetAsync("/api/v2/particular/clientes")).StatusCode);
        using var browserBearerReplay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        browserBearerReplay.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", browserLogin.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browserBearerReplay.GetAsync("/api/v2/particular/clientes")).StatusCode);
        using var cookieReplay = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        cookieReplay.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cookieReplay.GetAsync("/api/auth/session")).StatusCode);
        using var oldLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new { email = account.Email, senha = account.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        using var newLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new { email = account.Email, senha = newPassword });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task VerificationSaveInterceptorFailureRollsBackConfirmationLinkUseAndAudit()
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        var interceptor = new EmailVerifiedSaveFailureInterceptor();
        await using var api = CreateApi(clock, transport, saveChangesInterceptor: interceptor);
        var account = await CreateAccountAsync(api);
        var login = await LoginAsync(api, account);
        using var authenticated = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        authenticated.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var requested = await authenticated.PostAsync("/api/acesso/solicitar-verificacao-email", null);
        Assert.Equal(HttpStatusCode.Accepted, requested.StatusCode);
        Assert.Equal(1, await DispatchAsync(api));
        var token = ExtractToken(Assert.Single(transport.Messages).Body);
        var hash = AccountSecrets.Hash(token);

        using var anonymous = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var failed = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token });
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);

        await using var db = Fixture.CreateContext();
        Assert.False(await db.Users.Where(x => x.Id == account.Id).Select(x => x.EmailConfirmed).SingleAsync());
        Assert.Null((await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == hash)).UsedAt);
        Assert.Equal(0, await db.AuditEvents.CountAsync(x => x.Action == "EmailVerificado" && x.ResourceId == account.Id));
    }

    [Fact]
    public async Task FeatureOffHidesSelfServiceRoutesButKeepsManualRecoveryForUnconfirmedAccounts()
    {
        var clock = new MutableClock(InitialTime);
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(clock, transport, accountMessages: false);
        var (_, managerClient) = await CreateManagerAsync(api);
        using (managerClient)
        {
            var target = await CreateAccountAsync(api);
            using var anonymous = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            for (var i = 0; i < 6; i++)
            {
                using var recovery = await RecoverAsync(anonymous, $"disabled-{i}-{Guid.NewGuid():N}@synthetic.invalid");
                Assert.Equal(HttpStatusCode.NotFound, recovery.StatusCode);
                using var verificationRequest = await anonymous.PostAsync("/api/acesso/solicitar-verificacao-email", null);
                Assert.Equal(HttpStatusCode.NotFound, verificationRequest.StatusCode);
                using var verificationConsume = await anonymous.PostAsJsonAsync("/api/acesso/verificar-email", new { token = new string('A', 64) });
                Assert.Equal(HttpStatusCode.NotFound, verificationConsume.StatusCode);
            }

            using var manual = await managerClient.PostAsync($"/api/contas/{target.Id}/link", null);
            Assert.Equal(HttpStatusCode.OK, manual.StatusCode);
            var link = (await manual.Content.ReadFromJsonAsync<AccountLinkDto>())!;
            Assert.Equal("recuperacao", link.Finalidade);
            var newPassword = TestApi.Password();
            using var accepted = await managerClient.PostAsJsonAsync("/api/acesso/definir-senha", new { token = link.Token, senha = newPassword });
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

            await using var db = Fixture.CreateContext();
            var stored = await db.Users.AsNoTracking().SingleAsync(x => x.Id == target.Id);
            Assert.False(stored.EmailConfirmed);
            Assert.Equal(0, await db.Set<AccountMessageJob>().CountAsync(x => x.UserId == target.Id));
            Assert.Empty(transport.Messages);

            using var targetLogin = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            using var loginResponse = await targetLogin.PostAsJsonAsync("/api/auth/login", new { email = target.Email, senha = newPassword });
            Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        }
    }

    private TestApi CreateApi(MutableClock clock, MemoryEmailTransport transport, bool accountMessages = true,
        SaveChangesInterceptor? saveChangesInterceptor = null) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(clock);
        services.Configure<AccountEmailOptions>(options =>
        {
            options.AccountMessages = accountMessages;
            options.Transport = "local";
            options.AppName = "Agendamentos Integration Tests";
            options.Sender = "qa@synthetic.invalid";
            options.FrontendOrigin = "http://localhost";
            options.SyntheticRecipientDomain = "synthetic.invalid";
        });
        services.RemoveAll<IEmailTransport>();
        services.AddSingleton<IEmailTransport>(transport);
        if (saveChangesInterceptor is not null)
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(
                new InterceptingContextFactory(Fixture.ConnectionString, saveChangesInterceptor));
            services.RemoveAll<AppDbContext>();
            services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
        }
    });

    private async Task<TestAccount> CreateAccountAsync(TestApi api, bool confirmed = false, bool enabled = true, bool pending = false)
    {
        var email = $"account-{Guid.NewGuid():N}@synthetic.invalid";
        var password = TestApi.Password();
        await using var scope = api.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<AccountProvisioner>()
            .CreateAsync(email, "Conta de integração", () => Task.FromResult(password), CancellationToken.None);
        await using var db = Fixture.CreateContext();
        var user = await db.Users.SingleAsync(x => x.Id == created.User.Id);
        user.EmailConfirmed = confirmed;
        user.AccessEnabled = enabled;
        user.PendingInvitation = pending;
        await db.SaveChangesAsync();
        return new(created.User.Id, email, password);
    }

    private async Task<(TestAccount Account, HttpClient Client)> CreateManagerAsync(TestApi api)
    {
        var manager = await CreateAccountAsync(api);
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AccountAdministration>()
                .GrantManagerAsync(manager.Email, CancellationToken.None);
        var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await LoginAsync(api, manager)).AccessToken);
        return (manager, client);
    }

    private async Task<LoginDto> LoginAsync(TestApi api, TestAccount account)
    {
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, senha = account.Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginDto>())!;
    }

    private async Task<(LoginDto Login, string Cookie)> LoginBrowserAsync(TestApi api, TestAccount account)
    {
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, senha = account.Password });
        response.EnsureSuccessStatusCode();
        var cookie = response.Headers.GetValues("Set-Cookie").Select(x => x.Split(';')[0])
            .Single(x => x.StartsWith("AgendaSession=", StringComparison.Ordinal) && x.Length > "AgendaSession=".Length);
        return ((await response.Content.ReadFromJsonAsync<LoginDto>())!, cookie);
    }

    private static async Task<int> DispatchAsync(TestApi api, int limit = 1)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountMessageDispatcher>()
            .ProcessDueAsync(limit, CancellationToken.None);
    }

    private async Task<string> SecurityStampAsync(Guid userId)
    {
        await using var db = Fixture.CreateContext();
        return (await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId)).SecurityStamp!;
    }

    private async Task SetLockoutAsync(Guid userId, int failures, DateTime? lockoutEnd)
    {
        await using var db = Fixture.CreateContext();
        var user = await db.Users.SingleAsync(x => x.Id == userId);
        user.AccessFailedCount = failures;
        user.LockoutEnd = lockoutEnd;
        await db.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<PurposeLink>> SeedCrossPurposeLinksAsync(MutableClock clock, TestAccount owner,
        TestAccount invitation, TestAccount companyInvitee, TestAccount recovery, TestAccount unknown)
    {
        await using var db = Fixture.CreateContext();
        var now = clock.GetUtcNow().UtcDateTime;
        var inviteeUser = await db.Users.SingleAsync(x => x.Id == invitation.Id);
        var companyUser = await db.Users.SingleAsync(x => x.Id == companyInvitee.Id);
        var recoveryUser = await db.Users.SingleAsync(x => x.Id == recovery.Id);
        var unknownUser = await db.Users.SingleAsync(x => x.Id == unknown.Id);
        var company = new Empresa { Nome = "Empresa de integração", ProprietarioId = owner.Id };
        var invitationEntity = new CompanyInvitation
        {
            CompanyId = company.Id,
            Company = company,
            InviteeId = companyInvitee.Id,
            Invitee = companyUser,
            Role = PapelVinculo.Atendente,
            Status = InvitationStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(7)
        };
        db.Empresas.Add(company);
        db.CompanyInvitations.Add(invitationEntity);
        var entries = new[]
        {
            MakeLink(invitation, inviteeUser.SecurityStamp!, "convite", null, now.AddDays(1)),
            MakeLink(companyInvitee, companyUser.SecurityStamp!, "empresa", invitationEntity.Id, now.AddDays(7)),
            MakeLink(recovery, recoveryUser.SecurityStamp!, "recuperacao", null, now.AddMinutes(30)),
            MakeLink(unknown, unknownUser.SecurityStamp!, "desconhecido", null, now.AddDays(1))
        };
        db.AccountLinks.AddRange(entries.Select(x => x.Entity));
        await db.SaveChangesAsync();
        return entries;
    }

    private static PurposeLink MakeLink(TestAccount account, string securityStamp, string purpose,
        Guid? invitationId, DateTime expiresAt)
    {
        var token = AccountSecrets.Create();
        return new(new AccountLink
        {
            UserId = account.Id,
            CompanyInvitationId = invitationId,
            TokenHash = AccountSecrets.Hash(token)!,
            SecurityStamp = securityStamp,
            Purpose = purpose,
            ExpiresAt = expiresAt
        }, token, purpose);
    }

    private static async Task<HttpResponseMessage> RecoverAsync(HttpClient client, string email, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/acesso/recuperar-senha")
        {
            Content = JsonContent.Create(new { email })
        };
        if (forwardedFor is not null) request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        return await client.SendAsync(request);
    }

    private static async Task<ResponseSnapshot> SnapshotAsync(HttpResponseMessage response) => new(
        response.StatusCode,
        await response.Content.ReadAsByteArrayAsync(),
        response.Headers.Concat(response.Content.Headers)
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => $"{x.Key}:{string.Join(",", x.Value)}")
            .ToArray());

    private static string ExtractToken(string body)
    {
        const string marker = "token=";
        var index = body.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(index >= 0);
        var rest = body[(index + marker.Length)..];
        var end = rest.IndexOfAny([' ', '\n', '\r']);
        return Uri.UnescapeDataString(end < 0 ? rest : rest[..end]);
    }

    private sealed record TestAccount(Guid Id, string Email, string Password);
    private sealed record PurposeLink(AccountLink Entity, string Token, string Purpose);
    private sealed record ResponseSnapshot(HttpStatusCode StatusCode, byte[] Body, string[] Headers);

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan amount) => _now = _now.Add(amount);
    }

    private sealed class MemoryEmailTransport : IEmailTransport
    {
        private readonly ConcurrentQueue<EmailMessage> _messages = new();
        public IReadOnlyList<EmailMessage> Messages => _messages.ToArray();

        public Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _messages.Enqueue(message);
            return Task.FromResult(new EmailTransportResult(AccountMessageOutcome.Capturada));
        }
    }

    private sealed class EmailVerifiedSaveFailureInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<AuditEvent>()
                .Any(x => x.State == EntityState.Added && x.Entity.Action == "EmailVerificado") == true)
                throw new InvalidOperationException("Injected verification audit save failure.");
            return ValueTask.FromResult(result);
        }
    }

    private sealed class InterceptingContextFactory(string connectionString, SaveChangesInterceptor interceptor)
        : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString).AddInterceptors(interceptor).Options);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
