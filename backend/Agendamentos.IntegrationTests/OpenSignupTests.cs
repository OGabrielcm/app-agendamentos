using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class OpenSignupTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string NoticeVersion = "synthetic-v1";

    [Fact]
    public async Task DisabledSignupRoutesReturnNotFoundWithoutSpendingTheRateLimit()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(false, false, transport);
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        using var resources = await client.GetAsync("/api/acesso/recursos");
        Assert.Equal(HttpStatusCode.OK, resources.StatusCode);
        var flags = await resources.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(flags.GetProperty("cadastro").GetBoolean());
        Assert.False(flags.GetProperty("recuperacaoSenha").GetBoolean());

        for (var index = 0; index < 6; index++)
        {
            using var configuration = await client.GetAsync("/api/acesso/cadastro/configuracao");
            Assert.Equal(HttpStatusCode.NotFound, configuration.StatusCode);
            using var registration = await RegisterAsync(client, $"disabled-{index}-{Guid.NewGuid():N}@synthetic.invalid", "Nome provisório");
            Assert.Equal(HttpStatusCode.NotFound, registration.StatusCode);
            using var consultation = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new { token = new string('A', 64) });
            Assert.Equal(HttpStatusCode.NotFound, consultation.StatusCode);
            using var recovery = await client.PostAsJsonAsync("/api/acesso/recuperar-senha", new { email = $"disabled-{index}@synthetic.invalid" });
            Assert.Equal(HttpStatusCode.NotFound, recovery.StatusCode);
            using var verificationRequest = await client.PostAsync("/api/acesso/solicitar-verificacao-email", null);
            Assert.Equal(HttpStatusCode.NotFound, verificationRequest.StatusCode);
            using var verification = await client.PostAsJsonAsync("/api/acesso/verificar-email", new { token = new string('A', 64) });
            Assert.Equal(HttpStatusCode.NotFound, verification.StatusCode);
        }

        await using var db = Fixture.CreateContext();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.Set<AccountMessageJob>().CountAsync());
        Assert.Empty(transport.Messages);
    }

    [Fact]
    public async Task SignupResponsesDoNotRevealExistingAccountState()
    {
        var transport = new MemoryEmailTransport();
        await using var setup = CreateApi(true, true, transport);
        var pendingEmail = NewEmail();
        using (var setupClient = setup.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }))
        using (var response = await RegisterAsync(setupClient, pendingEmail, "Nome provisório antigo"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var verified = await CreateAccountAsync(setup, confirmed: true);
        var unverified = await CreateAccountAsync(setup);
        var blocked = await CreateAccountAsync(setup, confirmed: true, enabled: false);
        var adminInvite = await CreateAccountAsync(setup, pendingInvitation: true);
        var companyOwner = await CreateAccountAsync(setup, confirmed: true);
        var companyInvitee = await CreateAccountAsync(setup, pendingInvitation: true);
        await AddCompanyInvitationAsync(companyOwner.Id, companyInvitee.Id);

        var cases = new[]
        {
            new SignupCase(NewEmail(), "Novo pedido"),
            new SignupCase(pendingEmail, "Nome provisório confirmado"),
            new SignupCase(verified.Email, "Nome não deve substituir"),
            new SignupCase(unverified.Email, "Nome não deve substituir"),
            new SignupCase(blocked.Email, "Nome não deve substituir"),
            new SignupCase(adminInvite.Email, "Nome não deve substituir"),
            new SignupCase(companyInvitee.Email, "Nome não deve substituir")
        };
        var snapshots = new List<ResponseSnapshot>();

        await using var first = CreateApi(true, true, new MemoryEmailTransport());
        using (var client = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }))
        {
            foreach (var entry in cases.Take(5))
            {
                using var response = await RegisterAsync(client, entry.Email, entry.Name);
                snapshots.Add(await SnapshotAsync(response));
            }
        }

        await using var second = CreateApi(true, true, new MemoryEmailTransport());
        using (var client = second.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }))
        {
            foreach (var entry in cases.Skip(5))
            {
                using var response = await RegisterAsync(client, entry.Email, entry.Name);
                snapshots.Add(await SnapshotAsync(response));
            }
        }

        Assert.All(snapshots, snapshot => Assert.Equal(HttpStatusCode.Accepted, snapshot.StatusCode));
        foreach (var snapshot in snapshots.Skip(1))
            Assert.Equal(snapshots[0].Body, snapshot.Body);

        await using var db = Fixture.CreateContext();
        var pending = await db.Users.SingleAsync(x => x.Email == pendingEmail);
        var newUser = await db.Users.SingleAsync(x => x.Email == cases[0].Email);
        Assert.Equal("Nome provisório confirmado", pending.Nome);
        Assert.True(pending.PendingSignup);
        Assert.Null(pending.PrivacyNoticeVersion);
        Assert.Null(pending.PrivacyAcceptedAtUtc);
        Assert.True(newUser.PendingSignup);
        Assert.Null(newUser.PrivacyNoticeVersion);
        Assert.Null(newUser.PrivacyAcceptedAtUtc);

        var jobs = await db.Set<AccountMessageJob>().AsNoTracking().ToListAsync();
        Assert.Equal(3, jobs.Count);
        Assert.Single(jobs, x => x.UserId == newUser.Id && x.Kind == AccountMessageKind.ConfirmacaoCadastro);
        Assert.Single(jobs, x => x.UserId == pending.Id && x.Kind == AccountMessageKind.ConfirmacaoCadastro);
        Assert.Single(jobs, x => x.UserId == verified.Id && x.Kind == AccountMessageKind.AvisoCadastroExistente);
        Assert.DoesNotContain(jobs, x => x.UserId == unverified.Id || x.UserId == blocked.Id ||
            x.UserId == adminInvite.Id || x.UserId == companyInvitee.Id);
        foreach (var unchanged in new[] { verified, unverified, blocked, adminInvite, companyInvitee })
            Assert.Equal("Conta de integração", (await db.Users.SingleAsync(x => x.Id == unchanged.Id)).Nome);
        Assert.Empty(await db.AuditEvents.Where(x => x.ResourceId == newUser.Id || x.ResourceId == pending.Id ||
            x.ActorId == newUser.Id || x.ActorId == pending.Id).ToListAsync());
        Assert.Empty(transport.Messages);
    }

    [Fact]
    public async Task ConsentAndFinalNameAreWrittenOnlyWhenTheSignupLinkIsConsumed()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(true, true, transport);
        var email = NewEmail();
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var registration = await RegisterAsync(client, email, "Nome provisório enviado anonimamente");
        Assert.Equal(HttpStatusCode.Accepted, registration.StatusCode);

        Guid userId;
        DateTime createdAt;
        await using (var db = Fixture.CreateContext())
        {
            var pending = await db.Users.SingleAsync(x => x.Email == email);
            userId = pending.Id;
            createdAt = pending.SignupCreatedAtUtc!.Value;
            Assert.True(pending.PendingSignup);
            Assert.False(pending.EmailConfirmed);
            Assert.NotNull(pending.PasswordHash);
            Assert.Null(pending.PrivacyNoticeVersion);
            Assert.Null(pending.PrivacyAcceptedAtUtc);
            Assert.Empty(await db.AuditEvents.Where(x => x.ActorId == userId || x.ResourceId == userId).ToListAsync());
        }

        using (var login = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = TestApi.Password() }))
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        using var configuration = await client.GetAsync("/api/acesso/cadastro/configuracao");
        Assert.Equal(HttpStatusCode.OK, configuration.StatusCode);
        var publicConfiguration = await configuration.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(NoticeVersion, publicConfiguration.GetProperty("aceiteVersao").GetString());
        Assert.Equal("http://localhost/privacy", publicConfiguration.GetProperty("avisoPrivacidadeUrl").GetString());
        Assert.Equal("http://localhost/terms", publicConfiguration.GetProperty("termosUrl").GetString());

        Assert.Equal(1, await DispatchAsync(api));
        var message = Assert.Single(transport.Messages);
        var token = ExtractToken(message.Body);
        var hash = AccountSecrets.Hash(token);

        await using (var db = Fixture.CreateContext())
        {
            var job = await db.Set<AccountMessageJob>().AsNoTracking().SingleAsync(x => x.UserId == userId);
            var attempt = await db.Set<AccountMessageAttempt>().AsNoTracking().SingleAsync(x => x.JobId == job.Id);
            var link = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == hash);
            Assert.Equal(AccountMessageKind.ConfirmacaoCadastro, job.Kind);
            Assert.Equal(AccountMessageStatus.Captured, job.Status);
            Assert.Equal(AccountMessageKind.ConfirmacaoCadastro, attempt.Kind);
            Assert.Equal("cadastro", link.Purpose);
            Assert.Equal(attempt.ReservedAtUtc.AddHours(24), link.ExpiresAt);
            Assert.Null(link.UsedAt);
            Assert.Equal(createdAt, (await db.Users.SingleAsync(x => x.Id == userId)).SignupCreatedAtUtc);
        }

        using (var consultation = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new { token }))
        {
            Assert.Equal(HttpStatusCode.OK, consultation.StatusCode);
            var details = await consultation.Content.ReadFromJsonAsync<SignupLinkDetails>();
            Assert.Equal("Nome provisório enviado anonimamente", details!.Nome);
            Assert.Equal(NoticeVersion, details.AceiteVersao);
        }

        var finalName = "Nome informado pelo titular";
        var password = SignupPassword;
        using (var missingConsent = await client.PostAsJsonAsync("/api/acesso/definir-senha", new { token, senha = password, nome = finalName }))
            Assert.Equal(HttpStatusCode.BadRequest, missingConsent.StatusCode);
        using (var missingName = await client.PostAsJsonAsync("/api/acesso/definir-senha", new { token, senha = password, aceiteVersao = NoticeVersion }))
            Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
        using (var outdatedConsent = await client.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token,
            senha = password,
            nome = finalName,
            aceiteVersao = "old-version"
        }))
        {
            Assert.Equal(HttpStatusCode.Conflict, outdatedConsent.StatusCode);
            var error = await outdatedConsent.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("AVISO_DESATUALIZADO", error.GetProperty("codigo").GetString());
        }

        await using (var db = Fixture.CreateContext())
        {
            var pending = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
            Assert.True(pending.PendingSignup);
            Assert.NotNull(pending.PasswordHash);
            Assert.Null(pending.PrivacyNoticeVersion);
            Assert.Null(pending.PrivacyAcceptedAtUtc);
            Assert.Null((await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == hash)).UsedAt);
            Assert.Empty(await db.AuditEvents.Where(x => x.ResourceId == userId).ToListAsync());
        }

        using (var accepted = await client.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token,
            senha = password,
            nome = finalName,
            aceiteVersao = NoticeVersion
        }))
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
            var link = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == hash);
            var audit = Assert.Single(await db.AuditEvents.AsNoTracking()
                .Where(x => x.Action == "CadastroConcluido" && x.ResourceId == userId).ToListAsync());
            Assert.False(user.PendingSignup);
            Assert.True(user.EmailConfirmed);
            Assert.Null(user.SignupRequestedAtUtc);
            Assert.Equal(createdAt, user.SignupCreatedAtUtc);
            Assert.Equal(finalName, user.Nome);
            Assert.NotNull(user.PasswordHash);
            Assert.Equal(NoticeVersion, user.PrivacyNoticeVersion);
            Assert.NotNull(user.PrivacyAcceptedAtUtc);
            Assert.NotNull(link.UsedAt);
            Assert.Null(audit.Reason);
        }

        using (var repeated = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new { token }))
            Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);
        using (var login = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = password }))
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task SignupPasswordIsChosenUpfrontAndTheLinkOnlyConfirmsWithThatPassword()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(true, true, transport);
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var email = NewEmail();

        using (var weak = await client.PostAsJsonAsync("/api/acesso/cadastro",
                   new { nome = "Pessoa", email, aceiteVersao = NoticeVersion, senha = "fraca" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
            Assert.Equal("SENHA_FRACA", (await weak.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        }
        using (var missing = await client.PostAsJsonAsync("/api/acesso/cadastro",
                   new { nome = "Pessoa", email, aceiteVersao = NoticeVersion }))
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        await using (var db = Fixture.CreateContext())
            Assert.False(await db.Users.AnyAsync(x => x.Email == email));

        using (var first = await client.PostAsJsonAsync("/api/acesso/cadastro",
                   new { nome = "Nome Malicioso <a href=x>", email, aceiteVersao = NoticeVersion, senha = "Primeira!Senha2026" }))
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(1, await DispatchAsync(api));
        var firstMessage = Assert.Single(transport.Messages);
        var firstToken = ExtractToken(firstMessage.Body);
        Assert.Contains("Confirme seu e-mail", firstMessage.Subject);
        Assert.Contains("digite a senha que você escolheu", firstMessage.Body);
        Assert.DoesNotContain("Malicioso", firstMessage.Body);

        // Pedido repetido barrado pelos limites de envio não troca a senha nem derruba o link já enviado.
        string hashBefore;
        await using (var db = Fixture.CreateContext())
            hashBefore = (await db.Users.AsNoTracking().SingleAsync(x => x.Email == email)).PasswordHash!;
        using (var blocked = await client.PostAsJsonAsync("/api/acesso/cadastro",
                   new { nome = "Intrusa", email, aceiteVersao = NoticeVersion, senha = "Intrusa!Senha2026" }))
            Assert.Equal(HttpStatusCode.Accepted, blocked.StatusCode);
        Assert.Equal(0, await DispatchAsync(api));
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(x => x.Email == email);
            Assert.Equal(hashBefore, user.PasswordHash);
            Assert.DoesNotContain("Intrusa", user.Nome);
        }
        using (var stillValid = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new { token = firstToken }))
            Assert.Equal(HttpStatusCode.OK, stillValid.StatusCode);

        // Um novo pedido que gera e-mail troca a senha e invalida o link anterior.
        await using (var db = Fixture.CreateContext())
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE \"AccountMessageJobs\" SET \"CreatedAtUtc\" = \"CreatedAtUtc\" - interval '2 minutes'");
        using (var second = await client.PostAsJsonAsync("/api/acesso/cadastro",
                   new { nome = "Pessoa Real", email, aceiteVersao = NoticeVersion, senha = SignupPassword }))
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(1, await DispatchAsync(api));
        var token = ExtractToken(transport.Messages.Last().Body);
        using (var old = await client.PostAsJsonAsync("/api/acesso/definir-senha",
                   new { token = firstToken, senha = "Primeira!Senha2026", nome = "Pessoa Real", aceiteVersao = NoticeVersion }))
            Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);

        using (var wrong = await client.PostAsJsonAsync("/api/acesso/definir-senha",
                   new { token, senha = "Outra!Senha20266", nome = "Pessoa Real", aceiteVersao = NoticeVersion }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            Assert.Equal("SENHA_NAO_CONFERE", (await wrong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        }
        await using (var db = Fixture.CreateContext())
            Assert.True((await db.Users.AsNoTracking().SingleAsync(x => x.Email == email)).PendingSignup);
        using (var login = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = SignupPassword }))
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        using (var confirmed = await client.PostAsJsonAsync("/api/acesso/definir-senha",
                   new { token, senha = SignupPassword, nome = "Pessoa Real", aceiteVersao = NoticeVersion }))
            Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        using (var login = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = SignupPassword }))
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(x => x.Email == email);
            Assert.False(user.PendingSignup);
            Assert.True(user.EmailConfirmed);
        }
    }

    [Fact]
    public async Task SignupWindowCountsActivatedAccountsAndResendsDoNotUseTheGlobalNewAccountQuota()
    {
        var transport = new MemoryEmailTransport();
        await using var signupApi = CreateApi(true, true, transport);
        var activatedEmail = NewEmail();
        using var signupClient = signupApi.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using (var response = await RegisterAsync(signupClient, activatedEmail, "Nome provisório"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, await DispatchAsync(signupApi));
        var token = ExtractToken(Assert.Single(transport.Messages).Body);
        var activatedPassword = SignupPassword;
        using (var response = await signupClient.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token,
            senha = activatedPassword,
            nome = "Nome confirmado",
            aceiteVersao = NoticeVersion
        }))
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Guid activatedId;
        DateTime activatedCreatedAt;
        await using (var db = Fixture.CreateContext())
        {
            var active = await db.Users.SingleAsync(x => x.Email == activatedEmail);
            activatedId = active.Id;
            activatedCreatedAt = active.SignupCreatedAtUtc!.Value;
            Assert.False(active.PendingSignup);
        }

        var pendingSeeds = await SeedPendingAccountsAsync(48);
        await using (var db = Fixture.CreateContext())
        {
            var active = await db.Users.SingleAsync(x => x.Id == activatedId);
            Assert.Equal(activatedCreatedAt, active.SignupCreatedAtUtc);
            var cutoffBeforeRequests = (await DatabaseNowAsync(db)).AddHours(-1);
            Assert.Equal(49, await db.Users.CountAsync(x => x.SignupCreatedAtUtc > cutoffBeforeRequests));
        }

        await using var quotaApi = CreateApi(true, true, new MemoryEmailTransport());
        using var quotaClient = quotaApi.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var allowedEmail = NewEmail();
        var deniedEmail = NewEmail();
        using var allowed = await RegisterAsync(quotaClient, allowedEmail, "Cinquenta");
        using var denied = await RegisterAsync(quotaClient, deniedEmail, "Cinquenta e um");
        using (var resend = await RegisterAsync(quotaClient, pendingSeeds[0].Email, "Nome provisório reenviado"))
            Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, denied.StatusCode);
        Assert.Equal(await allowed.Content.ReadAsByteArrayAsync(), await denied.Content.ReadAsByteArrayAsync());

        await using var verification = Fixture.CreateContext();
        var cutoffAfterRequests = (await DatabaseNowAsync(verification)).AddHours(-1);
        var createdCount = await verification.Users.CountAsync(x => x.SignupCreatedAtUtc > cutoffAfterRequests);
        Assert.Equal(50, createdCount);
        Assert.False(await verification.Users.AnyAsync(x => x.Email == deniedEmail));
        var allowedUser = await verification.Users.SingleAsync(x => x.Email == allowedEmail);
        Assert.True(allowedUser.PendingSignup);
        var resentUser = await verification.Users.SingleAsync(x => x.Id == pendingSeeds[0].Id);
        Assert.Equal("Nome provisório reenviado", resentUser.Nome);
        Assert.Equal(pendingSeeds[0].CreatedAtUtc, resentUser.SignupCreatedAtUtc);
        Assert.True(resentUser.SignupRequestedAtUtc > pendingSeeds[0].RequestedAtUtc);
        Assert.Single(await verification.Set<AccountMessageJob>().Where(x => x.UserId == resentUser.Id &&
            x.Kind == AccountMessageKind.ConfirmacaoCadastro).ToListAsync());
        Assert.Equal(3, await verification.Set<AccountMessageJob>().CountAsync());
    }

    [Fact]
    public async Task SignupRateLimitAllowsFiveRequestsPerInstanceAndIsIndependentAcrossInstances()
    {
        await using var first = CreateApi(true, true, new MemoryEmailTransport());
        using var firstClient = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        for (var index = 0; index < 5; index++)
        {
            using var response = await RegisterAsync(firstClient, NewEmail(), $"Nome {index}");
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        using (var limited = await RegisterAsync(firstClient, NewEmail(), "Nome excedente"))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.True(int.TryParse(limited.Headers.RetryAfter?.ToString(), out var retryAfter));
            Assert.True(retryAfter >= 1);
        }

        await using var second = CreateApi(true, true, new MemoryEmailTransport());
        using var secondClient = second.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var otherInstance = await RegisterAsync(secondClient, NewEmail(), "Outro aplicativo");
        Assert.Equal(HttpStatusCode.Accepted, otherInstance.StatusCode);
    }

    [Fact]
    public async Task ConcurrentInstancesCannotBothCreateTheLastSignupAllowedInTheGlobalWindow()
    {
        await SeedPendingAccountsAsync(49);
        var barrier = new SignupCountBarrier();
        await using var first = CreateApi(true, true, new MemoryEmailTransport(), barrier);
        await using var second = CreateApi(true, true, new MemoryEmailTransport(), barrier);
        using var firstClient = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var secondClient = second.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var firstEmail = NewEmail();
        var secondEmail = NewEmail();
        var firstRequest = RegisterAsync(firstClient, firstEmail, "Última vaga");
        var secondRequest = RegisterAsync(secondClient, secondEmail, "Última vaga");
        var barrierError = await Record.ExceptionAsync(() => barrier.BothReads.Task.WaitAsync(TimeSpan.FromSeconds(30)));
        barrier.Release();
        using var firstResponse = await firstRequest;
        using var secondResponse = await secondRequest;
        Assert.Null(barrierError);
        Assert.Equal(2, barrier.InitialReadCount);
        Assert.All(barrier.InitialCounts, count => Assert.Equal(49, count));
        Assert.Equal(2, barrier.ContextIds.Distinct().Count());
        Assert.Equal(2, barrier.IsolationLevels.Count);
        Assert.All(barrier.IsolationLevels, isolation => Assert.Equal(IsolationLevel.Serializable, isolation));
        var firstSnapshot = await SnapshotAsync(firstResponse);
        var secondSnapshot = await SnapshotAsync(secondResponse);
        Assert.Equal(HttpStatusCode.Accepted, firstSnapshot.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, secondSnapshot.StatusCode);
        Assert.Equal(firstSnapshot.Body, secondSnapshot.Body);

        await using var db = Fixture.CreateContext();
        var cutoff = (await DatabaseNowAsync(db)).AddHours(-1);
        Assert.Equal(50, await db.Users.CountAsync(x => x.SignupCreatedAtUtc > cutoff));
        var created = await db.Users.Where(x => x.Email == firstEmail || x.Email == secondEmail).ToListAsync();
        Assert.Single(created);
        Assert.True(created[0].PendingSignup);
        Assert.Single(await db.Set<AccountMessageJob>().Where(x => x.UserId == created[0].Id &&
            x.Kind == AccountMessageKind.ConfirmacaoCadastro).ToListAsync());
    }

    [Fact]
    public async Task PendingSignupCannotUseVerificationOrRecoveryRequestsReservationsOrLinks()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(true, true, transport);
        var email = NewEmail();
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using (var response = await RegisterAsync(client, email, "Nome provisório"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        Guid userId;
        string stamp;
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Email == email);
            userId = user.Id;
            stamp = user.SecurityStamp!;
            var signupJob = await db.Set<AccountMessageJob>().SingleAsync(x => x.UserId == userId);
            signupJob.Status = AccountMessageStatus.Cancelled;
            await db.SaveChangesAsync();
        }

        using (var recovery = await client.PostAsJsonAsync("/api/acesso/recuperar-senha", new { email }))
            Assert.Equal(HttpStatusCode.Accepted, recovery.StatusCode);
        using (var verificationRequest = await client.PostAsync("/api/acesso/solicitar-verificacao-email", null))
            Assert.Equal(HttpStatusCode.Unauthorized, verificationRequest.StatusCode);

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<AccountAdministration>();
            Assert.False(await accounts.RequestVerificationAsync(userId, CancellationToken.None));
            var queue = scope.ServiceProvider.GetRequiredService<AccountMessageQueue>();
            Assert.False(await queue.EnqueueAsync(userId, AccountMessageKind.VerificacaoEmail, CancellationToken.None));
            Assert.False(await queue.EnqueueAsync(userId, AccountMessageKind.RecuperacaoSenha, CancellationToken.None));
        }

        var verificationToken = AccountSecrets.Create();
        var recoveryToken = AccountSecrets.Create();
        await using (var db = Fixture.CreateContext())
        {
            var now = await DatabaseNowAsync(db);
            db.AccountLinks.AddRange(
                new AccountLink
                {
                    UserId = userId,
                    TokenHash = AccountSecrets.Hash(verificationToken)!,
                    SecurityStamp = stamp,
                    Purpose = "verificacao",
                    ExpiresAt = now.AddDays(1)
                },
                new AccountLink
                {
                    UserId = userId,
                    TokenHash = AccountSecrets.Hash(recoveryToken)!,
                    SecurityStamp = stamp,
                    Purpose = "recuperacao",
                    ExpiresAt = now.AddDays(1)
                });
            db.Set<AccountMessageJob>().AddRange(
                new AccountMessageJob
                {
                    UserId = userId,
                    Kind = AccountMessageKind.VerificacaoEmail,
                    CreatedAtUtc = now,
                    NextAttemptAtUtc = now.AddMinutes(-1)
                },
                new AccountMessageJob
                {
                    UserId = userId,
                    Kind = AccountMessageKind.RecuperacaoSenha,
                    CreatedAtUtc = now,
                    NextAttemptAtUtc = now.AddMinutes(-1)
                });
            await db.SaveChangesAsync();
        }

        string? hashBefore;
        await using (var db = Fixture.CreateContext())
            hashBefore = (await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId)).PasswordHash;
        Assert.NotNull(hashBefore);
        using (var verify = await client.PostAsJsonAsync("/api/acesso/verificar-email", new { token = verificationToken }))
            Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
        using (var reset = await client.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token = recoveryToken,
            senha = TestApi.Password()
        }))
            Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);

        Assert.Equal(2, await DispatchAsync(api, 10));
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
            Assert.True(user.PendingSignup);
            Assert.False(user.EmailConfirmed);
            Assert.Equal(hashBefore, user.PasswordHash);
            Assert.Equal(3, await db.Set<AccountMessageJob>().CountAsync(x => x.UserId == userId));
            Assert.Equal(1, await db.Set<AccountMessageJob>().CountAsync(x => x.UserId == userId &&
                x.Kind == AccountMessageKind.RecuperacaoSenha && x.Status == AccountMessageStatus.Cancelled));
            Assert.Equal(1, await db.Set<AccountMessageJob>().CountAsync(x => x.UserId == userId &&
                x.Kind == AccountMessageKind.VerificacaoEmail && x.Status == AccountMessageStatus.Cancelled));
            Assert.Equal(0, await db.Set<AccountMessageAttempt>().CountAsync());
            Assert.Null((await db.AccountLinks.SingleAsync(x => x.TokenHash == AccountSecrets.Hash(verificationToken))).UsedAt);
            Assert.Null((await db.AccountLinks.SingleAsync(x => x.TokenHash == AccountSecrets.Hash(recoveryToken))).UsedAt);
            Assert.Equal(2, await db.AccountLinks.CountAsync(x => x.UserId == userId));
        }
        Assert.Empty(transport.Messages);
    }

    [Fact]
    public async Task OtherLinkPurposesCannotBeConsultedAsSignupAndSignupLinksCannotVerifyEmail()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(true, true, transport);
        var email = NewEmail();
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using (var response = await RegisterAsync(client, email, "Nome provisório"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, await DispatchAsync(api));
        var signupToken = ExtractToken(Assert.Single(transport.Messages).Body);

        var account = await CreateAccountAsync(api, confirmed: true);
        var tokens = new[] { "convite", "empresa", "recuperacao", "verificacao", "desconhecido" }
            .Select(purpose => new PurposeToken(purpose, AccountSecrets.Create()))
            .ToArray();
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Id == account.Id);
            var now = await DatabaseNowAsync(db);
            db.AccountLinks.AddRange(tokens.Select(entry => new AccountLink
            {
                UserId = account.Id,
                TokenHash = AccountSecrets.Hash(entry.Token)!,
                SecurityStamp = user.SecurityStamp!,
                Purpose = entry.Purpose,
                ExpiresAt = now.AddDays(1)
            }));
            await db.SaveChangesAsync();
        }

        foreach (var entry in tokens)
        {
            using var response = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new { token = entry.Token });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        using (var verification = await client.PostAsJsonAsync("/api/acesso/verificar-email", new { token = signupToken }))
            Assert.Equal(HttpStatusCode.BadRequest, verification.StatusCode);

        await using var verificationDb = Fixture.CreateContext();
        foreach (var entry in tokens)
            Assert.Null((await verificationDb.AccountLinks.AsNoTracking()
                .SingleAsync(x => x.TokenHash == AccountSecrets.Hash(entry.Token))).UsedAt);
        var signupLink = await verificationDb.AccountLinks.AsNoTracking()
            .SingleAsync(x => x.TokenHash == AccountSecrets.Hash(signupToken));
        Assert.Null(signupLink.UsedAt);
        Assert.Equal("cadastro", signupLink.Purpose);
        Assert.False(await verificationDb.Users.Where(x => x.Email == email).Select(x => x.EmailConfirmed).SingleAsync());
    }

    [Fact]
    public async Task SevenDaySignupDeadlineRejectsConsultConsumeAndReservation()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(true, true, transport);
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var consumedCandidateEmail = NewEmail();
        using (var response = await RegisterAsync(client, consumedCandidateEmail, "Nome provisório"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, await DispatchAsync(api));
        var token = ExtractToken(Assert.Single(transport.Messages).Body);
        var tokenHash = AccountSecrets.Hash(token);
        Guid expiredId;
        DateTime createdAt;
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Email == consumedCandidateEmail);
            expiredId = user.Id;
            createdAt = user.SignupCreatedAtUtc!.Value;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "AspNetUsers"
                SET "SignupRequestedAtUtc" = now() - interval '7 days' - interval '1 second'
                WHERE "Id" = {expiredId}
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "AccountLinks"
                SET "ExpiresAt" = now() + interval '1 day'
                WHERE "TokenHash" = {tokenHash}
                """);
        }

        using (var consultation = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new { token }))
            Assert.Equal(HttpStatusCode.BadRequest, consultation.StatusCode);
        using (var consumption = await client.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token,
            senha = TestApi.Password(),
            nome = "Nome final",
            aceiteVersao = NoticeVersion
        }))
            Assert.Equal(HttpStatusCode.BadRequest, consumption.StatusCode);

        var reserveCandidateEmail = NewEmail();
        using (var response = await RegisterAsync(client, reserveCandidateEmail, "Outro cadastro"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Guid reserveId;
        await using (var db = Fixture.CreateContext())
        {
            var candidate = await db.Users.SingleAsync(x => x.Email == reserveCandidateEmail);
            reserveId = candidate.Id;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "AspNetUsers"
                SET "SignupRequestedAtUtc" = now() - interval '7 days' - interval '1 second'
                WHERE "Id" = {reserveId}
                """);
        }

        Assert.Equal(1, await DispatchAsync(api, 10));
        await using (var db = Fixture.CreateContext())
        {
            var expired = await db.Users.AsNoTracking().SingleAsync(x => x.Id == expiredId);
            var expiredLink = await db.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == tokenHash);
            var expiredJob = await db.Set<AccountMessageJob>().AsNoTracking().SingleAsync(x => x.UserId == reserveId);
            Assert.True(expired.PendingSignup);
            Assert.False(expired.EmailConfirmed);
            Assert.Null(expired.PrivacyNoticeVersion);
            Assert.Null(expired.PrivacyAcceptedAtUtc);
            Assert.Equal(createdAt, expired.SignupCreatedAtUtc);
            Assert.Null(expiredLink.UsedAt);
            Assert.Equal(AccountMessageStatus.Cancelled, expiredJob.Status);
            Assert.Equal(0, expiredJob.AttemptCount);
            Assert.Empty(await db.Set<AccountMessageAttempt>().Where(x => x.JobId == expiredJob.Id).ToListAsync());
            Assert.Empty(await db.AccountLinks.Where(x => x.UserId == reserveId).ToListAsync());
            Assert.Empty(await db.AuditEvents.Where(x => x.ResourceId == expiredId || x.ResourceId == reserveId).ToListAsync());
        }
    }

    [Fact]
    public async Task SignupLinkExpiryIsCappedByTheSevenDayRequestDeadline()
    {
        var transport = new MemoryEmailTransport();
        await using var api = CreateApi(true, true, transport);
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var email = NewEmail();
        using (var response = await RegisterAsync(client, email, "Nome provisório"))
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        Guid userId;
        await using (var db = Fixture.CreateContext())
        {
            userId = await db.Users.Where(x => x.Email == email).Select(x => x.Id).SingleAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "AspNetUsers"
                SET "SignupRequestedAtUtc" = now() - interval '6 days' - interval '23 hours'
                WHERE "Id" = {userId}
                """);
        }

        Assert.Equal(1, await DispatchAsync(api));
        var token = ExtractToken(Assert.Single(transport.Messages).Body);
        await using var verification = Fixture.CreateContext();
        var user = await verification.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
        var jobId = await verification.Set<AccountMessageJob>().AsNoTracking()
            .Where(x => x.UserId == userId).Select(x => x.Id).SingleAsync();
        var attempt = await verification.Set<AccountMessageAttempt>().AsNoTracking().SingleAsync(x => x.JobId == jobId);
        var link = await verification.AccountLinks.AsNoTracking()
            .SingleAsync(x => x.TokenHash == AccountSecrets.Hash(token));
        Assert.Equal(user.SignupRequestedAtUtc!.Value.AddDays(7), link.ExpiresAt);
        Assert.True(link.ExpiresAt < attempt.ReservedAtUtc.AddHours(24));
    }

    private TestApi CreateApi(bool signupEnabled, bool accountMessages, MemoryEmailTransport transport,
        SignupCountBarrier? barrier = null) =>
        new(Fixture.ConnectionString, services =>
        {
            if (barrier is not null)
                services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(barrier));
            services.Configure<AccountEmailOptions>(options =>
            {
                options.AccountMessages = accountMessages;
                options.Transport = "local";
                options.AppName = "Agendamentos Integration Tests";
                options.Sender = "qa@synthetic.invalid";
                options.FrontendOrigin = "http://localhost";
                options.SyntheticRecipientDomain = "synthetic.invalid";
            });
            services.Configure<SignupOptions>(options =>
            {
                options.Enabled = signupEnabled;
                options.PrivacyNoticeVersion = NoticeVersion;
                options.PrivacyNoticeUrl = "http://localhost/privacy";
                options.TermsUrl = "http://localhost/terms";
            });
            services.RemoveAll<IEmailTransport>();
            services.AddSingleton<IEmailTransport>(transport);
        });

    private async Task<TestAccount> CreateAccountAsync(TestApi api, bool confirmed = false,
        bool enabled = true, bool pendingInvitation = false)
    {
        var email = NewEmail();
        var password = TestApi.Password();
        await using var scope = api.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<AccountProvisioner>()
            .CreateAsync(email, "Conta de integração", () => Task.FromResult(password), CancellationToken.None);
        await using var db = Fixture.CreateContext();
        var user = await db.Users.SingleAsync(x => x.Id == created.User.Id);
        user.EmailConfirmed = confirmed;
        user.AccessEnabled = enabled;
        user.PendingInvitation = pendingInvitation;
        await db.SaveChangesAsync();
        return new(created.User.Id, email, password);
    }

    private async Task AddCompanyInvitationAsync(Guid ownerId, Guid inviteeId)
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var company = new Empresa { Nome = "Empresa de integração", ProprietarioId = ownerId };
        db.CompanyInvitations.Add(new CompanyInvitation
        {
            CompanyId = company.Id,
            Company = company,
            InviteeId = inviteeId,
            Role = PapelVinculo.Atendente,
            Status = InvitationStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(7)
        });
        db.Empresas.Add(company);
        await db.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<SeededSignup>> SeedPendingAccountsAsync(int count)
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var seeded = Enumerable.Range(0, count).Select(index =>
        {
            var email = $"quota-{Guid.NewGuid():N}-{index}@synthetic.invalid";
            return new SeededSignup(Guid.NewGuid(), email, now, now);
        }).ToArray();
        db.Users.AddRange(seeded.Select(x => new Usuario
        {
            Id = x.Id,
            UserName = x.Email,
            NormalizedUserName = x.Email.ToUpperInvariant(),
            Email = x.Email,
            NormalizedEmail = x.Email.ToUpperInvariant(),
            EmailConfirmed = false,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            Nome = "Conta pendente",
            AccessEnabled = true,
            CanManageUsers = false,
            PendingInvitation = false,
            PendingSignup = true,
            SignupRequestedAtUtc = now,
            SignupCreatedAtUtc = now,
            LockoutEnabled = true
        }));
        await db.SaveChangesAsync();
        return seeded;
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email, string name) =>
        client.PostAsJsonAsync("/api/acesso/cadastro", new { nome = name, email, aceiteVersao = NoticeVersion, senha = SignupPassword });

    private const string SignupPassword = "Cadastro!Forte2026";

    private static async Task<ResponseSnapshot> SnapshotAsync(HttpResponseMessage response) => new(
        response.StatusCode,
        await response.Content.ReadAsByteArrayAsync());

    private static async Task<int> DispatchAsync(TestApi api, int limit = 1)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountMessageDispatcher>()
            .ProcessDueAsync(limit, CancellationToken.None);
    }

    private static async Task<DateTime> DatabaseNowAsync(AppDbContext db) =>
        await db.Database.SqlQuery<DateTime>($"SELECT now() AS \"Value\"").SingleAsync();

    private static string NewEmail() => $"signup-{Guid.NewGuid():N}@synthetic.invalid";

    private static string ExtractToken(string body)
    {
        const string marker = "token=";
        var index = body.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(index >= 0);
        var rest = body[(index + marker.Length)..];
        var end = rest.IndexOfAny([' ', '\n', '\r']);
        return Uri.UnescapeDataString(end < 0 ? rest : rest[..end]);
    }

    private sealed record SignupCase(string Email, string Name);
    private sealed record SeededSignup(Guid Id, string Email, DateTime CreatedAtUtc, DateTime RequestedAtUtc);
    private sealed record TestAccount(Guid Id, string Email, string Password);
    private sealed record PurposeToken(string Purpose, string Token);
    private sealed record ResponseSnapshot(HttpStatusCode StatusCode, byte[] Body);

    private sealed class SignupCountBarrier : DbCommandInterceptor
    {
        private readonly TaskCompletionSource<bool> _bothReads = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ConcurrentQueue<int> _initialCounts = new();
        private readonly ConcurrentQueue<Guid> _contextIds = new();
        private readonly ConcurrentQueue<IsolationLevel> _isolationLevels = new();
        private int _readSequence;

        public TaskCompletionSource<bool> BothReads => _bothReads;
        public int InitialReadCount => Math.Min(Volatile.Read(ref _readSequence), 2);
        public IReadOnlyCollection<int> InitialCounts => _initialCounts.ToArray();
        public IReadOnlyCollection<Guid> ContextIds => _contextIds.ToArray();
        public IReadOnlyCollection<IsolationLevel> IsolationLevels => _isolationLevels.ToArray();
        public void Release() => _release.TrySetResult(true);

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            await ObserveCountReadAsync(command, eventData, null, cancellationToken);
            return result;
        }

        public override async ValueTask<object?> ScalarExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
        {
            await ObserveCountReadAsync(command, eventData, result is null ? null : Convert.ToInt32(result), cancellationToken);
            return result;
        }

        private async Task ObserveCountReadAsync(DbCommand command, CommandExecutedEventData eventData,
            int? result, CancellationToken cancellationToken)
        {
            if (!IsSignupCount(command)) return;
            var ordinal = Interlocked.Increment(ref _readSequence);
            if (ordinal > 2) return;
            if (result is int count) _initialCounts.Enqueue(count);
            if (eventData.Context is { } context)
            {
                _contextIds.Enqueue(context.ContextId.InstanceId);
                if (context.Database.CurrentTransaction is { } transaction)
                    _isolationLevels.Enqueue(transaction.GetDbTransaction().IsolationLevel);
            }
            if (ordinal == 2) _bothReads.TrySetResult(true);
            await _release.Task.WaitAsync(cancellationToken);
        }

        private static bool IsSignupCount(DbCommand command) =>
            command.CommandText.Contains("SignupCreatedAtUtc", StringComparison.OrdinalIgnoreCase) &&
            command.CommandText.Contains("COUNT", StringComparison.OrdinalIgnoreCase);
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
}
