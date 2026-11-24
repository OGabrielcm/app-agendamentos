using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class SignupCleanupTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly SignupOptions EnabledSignup = new()
    {
        Enabled = true,
        PrivacyNoticeVersion = "privacy-v1",
        PrivacyNoticeUrl = "https://example.test/privacy",
        TermsUrl = "https://example.test/terms"
    };

    private SignupCleanup Cleanup() => new(ContextFactory(), Options.Create(EnabledSignup));

    [Fact]
    public async Task ExpiredSignupWithoutHistoryDeletesFinalJobAttemptCaptureAndLinkChain()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = PendingUser(now.AddDays(-8));
        db.Users.Add(user);

        var sentLink = SignupLink(user, now.AddDays(1));
        var capturedLink = SignupLink(user, now.AddDays(1));
        db.AccountLinks.AddRange(sentLink, capturedLink);
        var sent = MessageJob(user, AccountMessageKind.ConfirmacaoCadastro, AccountMessageStatus.Sent, now);
        var captured = MessageJob(user, AccountMessageKind.ConfirmacaoCadastro, AccountMessageStatus.Captured, now);
        var failed = MessageJob(user, AccountMessageKind.VerificacaoEmail, AccountMessageStatus.Failed, now, attempts: 3);
        var cancelled = MessageJob(user, AccountMessageKind.RecuperacaoSenha, AccountMessageStatus.Cancelled, now);
        db.Set<AccountMessageJob>().AddRange(sent, captured, failed, cancelled);
        await db.SaveChangesAsync();

        var sentAttempt = Attempt(sent, sentLink, now);
        var capturedAttempt = Attempt(captured, capturedLink, now, AccountMessageOutcome.Capturada);
        db.Set<AccountMessageAttempt>().AddRange(sentAttempt, capturedAttempt);
        await db.SaveChangesAsync();
        db.Set<AccountMessageCapture>().Add(new AccountMessageCapture
        {
            AttemptId = capturedAttempt.Id,
            CapturedAtUtc = now
        });
        await db.SaveChangesAsync();

        var processed = await Cleanup().ProcessAsync(100, CancellationToken.None);

        Assert.Equal(1, processed);
        await using var evidence = Fixture.CreateContext();
        Assert.False(await evidence.Users.AnyAsync(x => x.Id == user.Id));
        Assert.False(await evidence.AccountLinks.AnyAsync(x => x.UserId == user.Id));
        Assert.False(await evidence.Set<AccountMessageJob>().AnyAsync(x => x.UserId == user.Id));
        Assert.False(await evidence.Set<AccountMessageAttempt>().AnyAsync(x => x.JobId == sent.Id || x.JobId == captured.Id));
        Assert.False(await evidence.Set<AccountMessageCapture>().AnyAsync(x => x.AttemptId == capturedAttempt.Id));
    }

    [Theory]
    [InlineData(AccountMessageStatus.Queued)]
    [InlineData(AccountMessageStatus.Sending)]
    public async Task NonfinalJobPreventsDeletionWhenSignupHasNoHistory(AccountMessageStatus status)
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = PendingUser(now.AddDays(-8));
        db.Users.Add(user);
        var job = MessageJob(user, AccountMessageKind.ConfirmacaoCadastro,
            status == AccountMessageStatus.Sending ? AccountMessageStatus.Cancelled : status, now,
            attempts: status == AccountMessageStatus.Sending ? 1 : 0);
        db.Set<AccountMessageJob>().Add(job);
        await db.SaveChangesAsync();

        AccountMessageAttempt? attempt = null;
        AccountLink? link = null;
        if (status == AccountMessageStatus.Sending)
        {
            link = SignupLink(user, now.AddDays(1));
            db.AccountLinks.Add(link);
            await db.SaveChangesAsync();
            attempt = Attempt(job, link, now, AccountMessageOutcome.Reservada);
            db.Set<AccountMessageAttempt>().Add(attempt);
            await db.SaveChangesAsync();
            job.CurrentAttemptId = attempt.Id;
            job.Status = AccountMessageStatus.Sending;
            job.LeaseUntilUtc = now.AddMinutes(5);
            await db.SaveChangesAsync();
        }

        var processed = await Cleanup().ProcessAsync(100, CancellationToken.None);

        Assert.Equal(0, processed);
        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == user.Id && x.PendingSignup));
        var storedJob = await evidence.Set<AccountMessageJob>().SingleAsync(x => x.Id == job.Id);
        Assert.Equal(status, storedJob.Status);
        if (status == AccountMessageStatus.Sending)
        {
            Assert.Equal(attempt!.Id, storedJob.CurrentAttemptId);
            Assert.NotNull(storedJob.LeaseUntilUtc);
            Assert.Equal(AccountMessageOutcome.Reservada,
                (await evidence.Set<AccountMessageAttempt>().SingleAsync(x => x.Id == attempt.Id)).Outcome);
            Assert.True((await evidence.AccountLinks.SingleAsync(x => x.Id == link!.Id)).ExpiresAt > now);
        }
    }

    [Theory]
    [InlineData("audit-actor")]
    [InlineData("audit-resource")]
    [InlineData("company-invitation")]
    public async Task HistoricalSignupIsPreservedAndQueuedAndSendingConfirmationAreFenced(string history)
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = PendingUser(now.AddDays(-8));
        db.Users.Add(user);
        var sendingLink = SignupLink(user, now.AddDays(1));
        var extraLink = SignupLink(user, now.AddDays(2));
        db.AccountLinks.AddRange(sendingLink, extraLink);
        var sending = MessageJob(user, AccountMessageKind.ConfirmacaoCadastro, AccountMessageStatus.Cancelled, now, attempts: 1);
        var queued = MessageJob(user, AccountMessageKind.ConfirmacaoCadastro, AccountMessageStatus.Queued, now);
        db.Set<AccountMessageJob>().AddRange(sending, queued);

        AuditEvent? audit = null;
        CompanyInvitation? invitation = null;
        if (history == "audit-actor")
        {
            audit = new AuditEvent { ActorId = user.Id, Action = "SignupAuditActor", OccurredAt = now };
            db.AuditEvents.Add(audit);
        }
        else if (history == "audit-resource")
        {
            audit = new AuditEvent { ResourceId = user.Id, Action = "SignupAuditResource", OccurredAt = now };
            db.AuditEvents.Add(audit);
        }
        else
        {
            var owner = NormalUser();
            db.Users.Add(owner);
            var company = new Empresa { Nome = "Empresa de integração", ProprietarioId = owner.Id };
            invitation = new CompanyInvitation
            {
                CompanyId = company.Id,
                Company = company,
                InviteeId = user.Id,
                Invitee = user,
                Role = PapelVinculo.Atendente,
                Status = InvitationStatus.Pending,
                CreatedAtUtc = now.AddDays(-1),
                ExpiresAtUtc = now.AddDays(6)
            };
            db.Empresas.Add(company);
            db.CompanyInvitations.Add(invitation);
        }
        await db.SaveChangesAsync();

        var attempt = Attempt(sending, sendingLink, now);
        db.Set<AccountMessageAttempt>().Add(attempt);
        await db.SaveChangesAsync();
        sending.Status = AccountMessageStatus.Sending;
        sending.CurrentAttemptId = attempt.Id;
        sending.LeaseUntilUtc = now.AddMinutes(5);
        await db.SaveChangesAsync();

        var processed = await Cleanup().ProcessAsync(100, CancellationToken.None);

        Assert.Equal(1, processed);
        await using var evidence = Fixture.CreateContext();
        var completedAt = await DatabaseNowAsync(evidence);
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == user.Id && x.PendingSignup));
        Assert.True(await evidence.Set<AccountMessageJob>().Where(x => x.UserId == user.Id)
            .AllAsync(x => x.Status == AccountMessageStatus.Cancelled && x.CurrentAttemptId == null && x.LeaseUntilUtc == null));
        var storedAttempt = await evidence.Set<AccountMessageAttempt>().SingleAsync(x => x.Id == attempt.Id);
        Assert.Equal(AccountMessageOutcome.Substituida, storedAttempt.Outcome);
        Assert.NotNull(storedAttempt.FinishedAtUtc);
        Assert.All(await evidence.AccountLinks.Where(x => x.UserId == user.Id).ToArrayAsync(),
            link => Assert.True(link.ExpiresAt > now && link.ExpiresAt <= completedAt));
        if (audit is not null)
            Assert.True(await evidence.AuditEvents.AnyAsync(x => x.Id == audit.Id));
        if (invitation is not null)
            Assert.True(await evidence.CompanyInvitations.AnyAsync(x => x.Id == invitation.Id && x.InviteeId == user.Id));
    }

    [Fact]
    public async Task LateSendingOutcomeMayFinishItsAttemptButCannotReopenCleanupCancellation()
    {
        var factory = ContextFactory();
        var transport = new BarrierEmailTransport(AccountMessageOutcome.Aceita);
        DateTime reservedAt;
        await using (var db = Fixture.CreateContext())
        {
            var now = await DatabaseNowAsync(db);
            reservedAt = now;
            var user = PendingUser(now.AddDays(-6));
            db.Users.Add(user);
            var job = MessageJob(user, AccountMessageKind.ConfirmacaoCadastro, AccountMessageStatus.Queued, now);
            db.Set<AccountMessageJob>().Add(job);
            db.AuditEvents.Add(new AuditEvent
            {
                ResourceId = user.Id,
                Action = "SignupHasHistory",
                OccurredAt = now
            });
            await db.SaveChangesAsync();
        }

        var dispatcher = new AccountMessageDispatcher(factory, transport,
            Options.Create(new AccountEmailOptions
            {
                AccountMessages = true,
                Transport = "local",
                AppName = "Integration Tests",
                Sender = "no-reply@synthetic.invalid",
                FrontendOrigin = "http://localhost",
                SyntheticRecipientDomain = "synthetic.invalid"
            }), TimeProvider.System);
        var dispatchTask = dispatcher.ProcessDueAsync(1, CancellationToken.None);
        await transport.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Guid userId;
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.PendingSignup);
            userId = user.Id;
            var originalCreatedAt = user.SignupCreatedAtUtc;
            var now = await DatabaseNowAsync(db);
            user.SignupRequestedAtUtc = now.AddDays(-8);
            await db.SaveChangesAsync();
            Assert.Equal(originalCreatedAt, (await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId)).SignupCreatedAtUtc);
        }

        Assert.Equal(1, await Cleanup().ProcessAsync(100, CancellationToken.None));
        transport.Release.TrySetResult();
        Assert.Equal(1, await dispatchTask.WaitAsync(TimeSpan.FromSeconds(10)));

        await using var evidence = Fixture.CreateContext();
        var jobAfterLateResult = await evidence.Set<AccountMessageJob>().SingleAsync(x => x.UserId == userId);
        var attempt = await evidence.Set<AccountMessageAttempt>().SingleAsync(x => x.JobId == jobAfterLateResult.Id);
        var link = await evidence.AccountLinks.SingleAsync(x => x.Id == attempt.AccountLinkId);
        Assert.Equal(AccountMessageStatus.Cancelled, jobAfterLateResult.Status);
        Assert.Null(jobAfterLateResult.CurrentAttemptId);
        Assert.Null(jobAfterLateResult.LeaseUntilUtc);
        Assert.Equal(AccountMessageOutcome.Aceita, attempt.Outcome);
        var finishedAt = await DatabaseNowAsync(evidence);
        Assert.True(link.ExpiresAt > reservedAt && link.ExpiresAt <= finishedAt);
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == userId && x.PendingSignup));
    }

    [Fact]
    public async Task KeysetPagingContinuesPastHistoricalFirstPage()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var users = new[] { PendingUser(now.AddDays(-8)), PendingUser(now.AddDays(-8)), PendingUser(now.AddDays(-8)) };
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
        var userIds = users.Select(user => user.Id).ToArray();
        var orderedIds = await db.Users.AsNoTracking().Where(x => userIds.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync();
        db.AuditEvents.AddRange(orderedIds.Take(2).Select(id => new AuditEvent
        {
            ResourceId = id,
            Action = "SignupHasHistory",
            OccurredAt = now
        }));
        await db.SaveChangesAsync();

        var processed = await Cleanup().ProcessAsync(2, CancellationToken.None);

        Assert.Equal(1, processed);
        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == orderedIds[0]));
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == orderedIds[1]));
        Assert.False(await evidence.Users.AnyAsync(x => x.Id == orderedIds[2]));
    }

    [Fact]
    public async Task UsesDatabaseClockForSevenDayCutoffAndExpirationAndKeepsCreatedAtIndependent()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var expired = PendingUser(now.AddDays(-7).AddSeconds(-2), createdAt: now.AddMinutes(-2));
        var recent = PendingUser(now.AddDays(-7).AddSeconds(2), createdAt: now.AddDays(-8));
        db.Users.AddRange(expired, recent);
        var expiredLink = SignupLink(expired, now.AddDays(1));
        var recentLink = SignupLink(recent, now.AddDays(1));
        db.AccountLinks.AddRange(expiredLink, recentLink);
        db.AuditEvents.Add(new AuditEvent
        {
            ResourceId = expired.Id,
            Action = "SignupHasHistory",
            OccurredAt = now
        });
        await db.SaveChangesAsync();

        var processed = await Cleanup().ProcessAsync(100, CancellationToken.None);

        Assert.Equal(1, processed);
        await using var evidence = Fixture.CreateContext();
        var storedExpired = await evidence.AccountLinks.AsNoTracking().SingleAsync(x => x.Id == expiredLink.Id);
        var databaseNow = await DatabaseNowAsync(evidence);
        Assert.InRange(Math.Abs((databaseNow - storedExpired.ExpiresAt).TotalSeconds), 0, 3);
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == expired.Id && x.SignupCreatedAtUtc == now.AddMinutes(-2)));
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == recent.Id && x.SignupCreatedAtUtc == now.AddDays(-8)));
        Assert.True((await evidence.AccountLinks.AsNoTracking().SingleAsync(x => x.Id == recentLink.Id)).ExpiresAt > databaseNow);
    }

    [Fact]
    public async Task ActivatedAccountIsNeverDeletedAndCleanupAndConfirmationAreSafeInEitherSerializedOrder()
    {
        var api = CreateSignupApi();
        Guid activatedId;
        Guid expiredId;
        string liveToken;
        string expiredToken;
        DateTime requestedAt;
        await using (var db = Fixture.CreateContext())
        {
            var now = await DatabaseNowAsync(db);
            var activatedFirst = PendingUser(now.AddDays(-6), createdAt: now.AddDays(-8));
            var expiredFirst = PendingUser(now.AddDays(-8));
            activatedId = activatedFirst.Id;
            expiredId = expiredFirst.Id;
            requestedAt = now.AddDays(-8);
            db.Users.AddRange(activatedFirst, expiredFirst);
            liveToken = AccountSecrets.Create();
            expiredToken = AccountSecrets.Create();
            db.AccountLinks.AddRange(
                SignupLink(activatedFirst, now.AddDays(1), liveToken),
                SignupLink(expiredFirst, now.AddDays(1), expiredToken));
            db.AuditEvents.Add(new AuditEvent
            {
                ResourceId = expiredFirst.Id,
                Action = "SignupHasHistory",
                OccurredAt = now
            });
            await db.SaveChangesAsync();
        }

        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var activated = await client.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token = liveToken,
            senha = TestApi.Password(),
            nome = "Conta ativada",
            aceiteVersao = "privacy-v1"
        });
        Assert.Equal(HttpStatusCode.NoContent, activated.StatusCode);
        Assert.Equal(1, await Cleanup().ProcessAsync(100, CancellationToken.None));
        using var consultExpired = await client.PostAsJsonAsync("/api/acesso/cadastro/consultar", new
        {
            token = expiredToken
        });
        Assert.Equal(HttpStatusCode.BadRequest, consultExpired.StatusCode);
        using var expired = await client.PostAsJsonAsync("/api/acesso/definir-senha", new
        {
            token = expiredToken,
            senha = TestApi.Password(),
            nome = "Conta expirada",
            aceiteVersao = "privacy-v1"
        });
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);

        await using var evidence = Fixture.CreateContext();
        var activatedUser = await evidence.Users.AsNoTracking().SingleAsync(x => x.Id == activatedId);
        Assert.False(activatedUser.PendingSignup);
        Assert.Null(activatedUser.SignupRequestedAtUtc);
        Assert.Equal(requestedAt, activatedUser.SignupCreatedAtUtc);
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == expiredId && x.PendingSignup));
        Assert.Null((await evidence.AccountLinks.AsNoTracking().SingleAsync(x => x.TokenHash == AccountSecrets.Hash(expiredToken))).UsedAt);
    }

    [Fact]
    public async Task UnmodeledRestrictiveForeignKeyIsPreservedAsSignupHistory()
    {
        Guid userId;
        Guid linkId;
        DateTime requestedAt;
        await using (var db = Fixture.CreateContext())
        {
            var now = await DatabaseNowAsync(db);
            requestedAt = now;
            var user = PendingUser(now.AddDays(-8));
            userId = user.Id;
            var link = SignupLink(user, now.AddDays(1));
            linkId = link.Id;
            db.Users.Add(user);
            db.AccountLinks.Add(link);
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TABLE \"SignupCleanupUnexpectedRefs\" (\"UserId\" uuid NOT NULL REFERENCES \"AspNetUsers\"(\"Id\"))");
        }

        try
        {
            await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand(
                    "INSERT INTO \"SignupCleanupUnexpectedRefs\" (\"UserId\") VALUES (@userId)", connection);
                command.Parameters.AddWithValue("userId", userId);
                await command.ExecuteNonQueryAsync();
            }

            Assert.Equal(1, await Cleanup().ProcessAsync(100, CancellationToken.None));
            // The reference itself is history: the account and active signup links must be retained.
            // The cleanup expires active links rather than deleting them.
            await using var evidence = Fixture.CreateContext();
            Assert.True(await evidence.Users.AnyAsync(x => x.Id == userId && x.PendingSignup));
            var link = await evidence.AccountLinks.SingleAsync(x => x.Id == linkId);
            var completedAt = await DatabaseNowAsync(evidence);
            Assert.InRange(link.ExpiresAt, requestedAt, completedAt);
            await using var check = new NpgsqlConnection(Fixture.ConnectionString);
            await check.OpenAsync();
            await using var reference = new NpgsqlCommand(
                "SELECT COUNT(*) FROM \"SignupCleanupUnexpectedRefs\" WHERE \"UserId\" = @userId", check);
            reference.Parameters.AddWithValue("userId", userId);
            Assert.Equal(1L, await reference.ExecuteScalarAsync());
        }
        finally
        {
            await using var db = Fixture.CreateContext();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"SignupCleanupUnexpectedRefs\"");
        }
    }

    [Fact]
    public async Task UnmodeledCascadeForeignKeyPreservesAccountReferenceAndSignupLink()
    {
        Guid userId;
        Guid linkId;
        DateTime requestedAt;
        await using (var db = Fixture.CreateContext())
        {
            var now = await DatabaseNowAsync(db);
            requestedAt = now;
            var user = PendingUser(now.AddDays(-8));
            userId = user.Id;
            var link = SignupLink(user, now.AddDays(1));
            linkId = link.Id;
            db.Users.Add(user);
            db.AccountLinks.Add(link);
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TABLE \"SignupCleanupUnexpectedCascadeRefs\" (\"UserId\" uuid NOT NULL REFERENCES \"AspNetUsers\"(\"Id\") ON DELETE CASCADE)");
        }

        try
        {
            await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand(
                    "INSERT INTO \"SignupCleanupUnexpectedCascadeRefs\" (\"UserId\") VALUES (@userId)", connection);
                command.Parameters.AddWithValue("userId", userId);
                await command.ExecuteNonQueryAsync();
            }

            Assert.Equal(1, await Cleanup().ProcessAsync(100, CancellationToken.None));
            await using var evidence = Fixture.CreateContext();
            Assert.True(await evidence.Users.AnyAsync(x => x.Id == userId && x.PendingSignup));
            var link = await evidence.AccountLinks.SingleAsync(x => x.Id == linkId);
            var completedAt = await DatabaseNowAsync(evidence);
            Assert.InRange(link.ExpiresAt, requestedAt, completedAt);
            await using var referenceConnection = new NpgsqlConnection(Fixture.ConnectionString);
            await referenceConnection.OpenAsync();
            await using var reference = new NpgsqlCommand(
                "SELECT COUNT(*) FROM \"SignupCleanupUnexpectedCascadeRefs\" WHERE \"UserId\" = @userId", referenceConnection);
            reference.Parameters.AddWithValue("userId", userId);
            Assert.Equal(1L, await reference.ExecuteScalarAsync());
        }
        finally
        {
            await using var db = Fixture.CreateContext();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"SignupCleanupUnexpectedCascadeRefs\"");
        }
    }

    [Fact]
    public async Task UpgradeFromFilledAccountQueuePreservesEvidenceBackfillsAttemptKindsAndAddsSignupDefaults()
    {
        const string accountMessageMigration = "20261104191048_AddAccountMessageQueue";
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var baseline = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await baseline.GetService<IMigrator>().MigrateAsync(accountMessageMigration);

        var now = await DatabaseNowAsync(baseline);
        var user = NormalUser();
        var probe = NormalUser();
        var verificationLink = LegacyLink(user, "verificacao", now.AddHours(24));
        var recoveryLink = LegacyLink(user, "recuperacao", now.AddMinutes(30));
        var verificationJob = MessageJob(user, AccountMessageKind.VerificacaoEmail,
            AccountMessageStatus.Captured, now, attempts: 1);
        var recoveryJob = MessageJob(user, AccountMessageKind.RecuperacaoSenha,
            AccountMessageStatus.Sent, now, attempts: 1);
        var verificationAttempt = Attempt(verificationJob, verificationLink, now.AddMinutes(-3),
            AccountMessageOutcome.Capturada);
        verificationAttempt.ProviderMessageId = "legacy-capture-message-id";
        var recoveryAttempt = Attempt(recoveryJob, recoveryLink, now.AddMinutes(-2),
            AccountMessageOutcome.Aceita);
        recoveryAttempt.ProviderMessageId = "legacy-accepted-message-id";
        recoveryAttempt.FailureCode = null;
        var capture = new AccountMessageCapture
        {
            AttemptId = verificationAttempt.Id,
            CapturedAtUtc = now.AddMinutes(-2)
        };

        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
                         HistoricalMigrationModel.Target(baseline, accountMessageMigration)))
        {
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, probe);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountLink).FullName!, verificationLink);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountLink).FullName!, recoveryLink);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountMessageJob).FullName!, verificationJob);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountMessageJob).FullName!, recoveryJob);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountMessageAttempt).FullName!, verificationAttempt);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountMessageAttempt).FullName!, recoveryAttempt);
            HistoricalMigrationModel.AddRow(historical, typeof(AccountMessageCapture).FullName!, capture);
            await historical.SaveChangesAsync();
        }

        await baseline.Database.MigrateAsync();
        Assert.Empty(await baseline.Database.GetPendingMigrationsAsync());

        var migratedUser = await baseline.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id);
        Assert.True(migratedUser.EmailConfirmed);
        Assert.False(migratedUser.PendingSignup);
        Assert.Null(migratedUser.SignupRequestedAtUtc);
        Assert.Null(migratedUser.SignupCreatedAtUtc);
        Assert.Null(migratedUser.PrivacyNoticeVersion);
        Assert.Null(migratedUser.PrivacyAcceptedAtUtc);

        var migratedProbe = await baseline.Users.AsNoTracking().SingleAsync(x => x.Id == probe.Id);
        Assert.False(migratedProbe.PendingSignup);
        Assert.Null(migratedProbe.SignupRequestedAtUtc);
        Assert.Null(migratedProbe.SignupCreatedAtUtc);
        Assert.Null(migratedProbe.PrivacyNoticeVersion);
        Assert.Null(migratedProbe.PrivacyAcceptedAtUtc);

        var jobs = await baseline.Set<AccountMessageJob>().AsNoTracking()
            .Where(x => x.UserId == user.Id).ToDictionaryAsync(x => x.Id);
        Assert.Equal(new[] { verificationJob.Id, recoveryJob.Id }.Order().ToArray(), jobs.Keys.Order().ToArray());
        Assert.Equal(AccountMessageStatus.Captured, jobs[verificationJob.Id].Status);
        Assert.Equal(AccountMessageStatus.Sent, jobs[recoveryJob.Id].Status);
        Assert.All(jobs.Values, job =>
        {
            Assert.Null(job.CurrentAttemptId);
            Assert.Null(job.LeaseUntilUtc);
            Assert.Equal(1, job.AttemptCount);
        });
        Assert.Equal(verificationJob.CreatedAtUtc, jobs[verificationJob.Id].CreatedAtUtc);
        Assert.Equal(recoveryJob.CreatedAtUtc, jobs[recoveryJob.Id].CreatedAtUtc);
        Assert.Equal(verificationJob.NextAttemptAtUtc, jobs[verificationJob.Id].NextAttemptAtUtc);
        Assert.Equal(recoveryJob.NextAttemptAtUtc, jobs[recoveryJob.Id].NextAttemptAtUtc);
        Assert.Equal(verificationJob.SentAtUtc, jobs[verificationJob.Id].SentAtUtc);
        Assert.Equal(recoveryJob.SentAtUtc, jobs[recoveryJob.Id].SentAtUtc);

        var attempts = await baseline.Set<AccountMessageAttempt>().AsNoTracking()
            .Where(x => x.JobId == verificationJob.Id || x.JobId == recoveryJob.Id)
            .ToDictionaryAsync(x => x.Id);
        Assert.Equal(new[] { verificationAttempt.Id, recoveryAttempt.Id }.Order().ToArray(), attempts.Keys.Order().ToArray());
        Assert.Equal(AccountMessageKind.VerificacaoEmail, attempts[verificationAttempt.Id].Kind);
        Assert.Equal(AccountMessageKind.RecuperacaoSenha, attempts[recoveryAttempt.Id].Kind);
        Assert.Equal(jobs[verificationJob.Id].Kind, attempts[verificationAttempt.Id].Kind);
        Assert.Equal(jobs[recoveryJob.Id].Kind, attempts[recoveryAttempt.Id].Kind);
        Assert.Equal(verificationAttempt.AccountLinkId, attempts[verificationAttempt.Id].AccountLinkId);
        Assert.Equal(recoveryAttempt.AccountLinkId, attempts[recoveryAttempt.Id].AccountLinkId);
        Assert.Equal(verificationAttempt.Outcome, attempts[verificationAttempt.Id].Outcome);
        Assert.Equal(recoveryAttempt.Outcome, attempts[recoveryAttempt.Id].Outcome);
        Assert.Equal(verificationAttempt.ReservedAtUtc, attempts[verificationAttempt.Id].ReservedAtUtc);
        Assert.Equal(verificationAttempt.FinishedAtUtc, attempts[verificationAttempt.Id].FinishedAtUtc);
        Assert.Equal(recoveryAttempt.ReservedAtUtc, attempts[recoveryAttempt.Id].ReservedAtUtc);
        Assert.Equal(recoveryAttempt.FinishedAtUtc, attempts[recoveryAttempt.Id].FinishedAtUtc);
        Assert.Equal(verificationAttempt.ProviderMessageId, attempts[verificationAttempt.Id].ProviderMessageId);
        Assert.Equal(recoveryAttempt.ProviderMessageId, attempts[recoveryAttempt.Id].ProviderMessageId);
        Assert.Equal(verificationAttempt.FailureCode, attempts[verificationAttempt.Id].FailureCode);
        Assert.Equal(recoveryAttempt.FailureCode, attempts[recoveryAttempt.Id].FailureCode);

        var links = await baseline.AccountLinks.AsNoTracking().Where(x => x.UserId == user.Id)
            .ToDictionaryAsync(x => x.Id);
        Assert.Equal(new[] { verificationLink.Id, recoveryLink.Id }.Order().ToArray(), links.Keys.Order().ToArray());
        Assert.Equal(verificationLink.TokenHash, links[verificationLink.Id].TokenHash);
        Assert.Equal(recoveryLink.TokenHash, links[recoveryLink.Id].TokenHash);
        Assert.Equal(verificationLink.Purpose, links[verificationLink.Id].Purpose);
        Assert.Equal(recoveryLink.Purpose, links[recoveryLink.Id].Purpose);
        Assert.Equal(verificationLink.SecurityStamp, links[verificationLink.Id].SecurityStamp);
        Assert.Equal(recoveryLink.SecurityStamp, links[recoveryLink.Id].SecurityStamp);
        Assert.Equal(verificationLink.ExpiresAt, links[verificationLink.Id].ExpiresAt);
        Assert.Equal(recoveryLink.ExpiresAt, links[recoveryLink.Id].ExpiresAt);
        Assert.Null(links[verificationLink.Id].UsedAt);
        Assert.Null(links[recoveryLink.Id].UsedAt);
        var migratedCapture = await baseline.Set<AccountMessageCapture>().SingleAsync(x => x.AttemptId == capture.AttemptId);
        Assert.Equal(capture.CapturedAtUtc, migratedCapture.CapturedAtUtc);

        await AssertSignupChecksAndCreationTimestampTriggerAsync(connection, probe.Id, now);

        var applied = (await baseline.Database.GetAppliedMigrationsAsync()).ToArray();
        var downError = Assert.Throws<NotSupportedException>(() => baseline.GetService<IMigrator>().GenerateScript(
            baseline.Database.GetMigrations().Single(x => x.EndsWith("_AddPendingSignup")), accountMessageMigration));
        Assert.Contains("reversão", downError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(applied, (await baseline.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(2, await baseline.Set<AccountMessageJob>().CountAsync(x => x.UserId == user.Id));
        Assert.Equal(2, await baseline.Set<AccountMessageAttempt>().CountAsync(x => x.JobId == verificationJob.Id || x.JobId == recoveryJob.Id));
        Assert.Equal(1, await baseline.Set<AccountMessageCapture>().CountAsync(x => x.AttemptId == capture.AttemptId));
    }

    private static AccountLink LegacyLink(Usuario user, string purpose, DateTime expiresAt) => new()
    {
        UserId = user.Id,
        TokenHash = AccountSecrets.Hash(AccountSecrets.Create())!,
        SecurityStamp = user.SecurityStamp!,
        Purpose = purpose,
        ExpiresAt = expiresAt
    };

    private static async Task AssertSignupChecksAndCreationTimestampTriggerAsync(string connection, Guid userId,
        DateTime now)
    {
        await using var database = new NpgsqlConnection(connection);
        await database.OpenAsync();
        var immutableAt = now.AddMinutes(-2);
        await using (var initialize = new NpgsqlCommand("""
            UPDATE "AspNetUsers"
            SET "PendingSignup" = TRUE, "SignupCreatedAtUtc" = @createdAt,
                "SignupRequestedAtUtc" = @createdAt, "EmailConfirmed" = FALSE,
                "PasswordHash" = NULL, "PendingInvitation" = FALSE, "CanManageUsers" = FALSE
            WHERE "Id" = @id
            """, database))
        {
            initialize.Parameters.AddWithValue("createdAt", immutableAt);
            initialize.Parameters.AddWithValue("id", userId);
            Assert.Equal(1, await initialize.ExecuteNonQueryAsync());
        }

        await using (var mutateCreatedAt = new NpgsqlCommand(
                         "UPDATE \"AspNetUsers\" SET \"SignupCreatedAtUtc\" = @newValue WHERE \"Id\" = @id", database))
        {
            mutateCreatedAt.Parameters.AddWithValue("newValue", immutableAt.AddSeconds(1));
            mutateCreatedAt.Parameters.AddWithValue("id", userId);
            var error = await Assert.ThrowsAsync<PostgresException>(() => mutateCreatedAt.ExecuteNonQueryAsync());
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
            Assert.Contains("Signup creation timestamp is immutable", error.MessageText, StringComparison.Ordinal);
        }

        // Desde 24/11/2026 o cadastro pendente guarda a senha escolhida no formulário (ainda sem acesso).
        await using (var setHash = new NpgsqlCommand(
            "UPDATE \"AspNetUsers\" SET \"PasswordHash\" = 'synthetic-hash' WHERE \"Id\" = @id", database))
        {
            setHash.Parameters.AddWithValue("id", userId);
            Assert.Equal(1, await setHash.ExecuteNonQueryAsync());
        }
        await AssertSignupCheckViolationAsync(database,
            "UPDATE \"AspNetUsers\" SET \"PendingInvitation\" = TRUE WHERE \"Id\" = @id", userId);
        await AssertSignupCheckViolationAsync(database,
            "UPDATE \"AspNetUsers\" SET \"CanManageUsers\" = TRUE WHERE \"Id\" = @id", userId);
    }

    private static async Task AssertSignupCheckViolationAsync(NpgsqlConnection connection, string sql, Guid userId)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", userId);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    private TestApi CreateSignupApi() => new(Fixture.ConnectionString, services =>
    {
        services.Configure<SignupOptions>(options =>
        {
            options.Enabled = true;
            options.PrivacyNoticeVersion = "privacy-v1";
            options.PrivacyNoticeUrl = "https://example.test/privacy";
            options.TermsUrl = "https://example.test/terms";
        });
        services.Configure<AccountEmailOptions>(options =>
        {
            options.AccountMessages = true;
            options.Transport = "local";
            options.AppName = "Agendamentos Integration Tests";
            options.Sender = "no-reply@synthetic.invalid";
            options.FrontendOrigin = "http://localhost";
            options.SyntheticRecipientDomain = "synthetic.invalid";
        });
    });

    private IDbContextFactory<AppDbContext> ContextFactory() => new TestContextFactory(Fixture.ConnectionString);

    private static Usuario PendingUser(DateTime requestedAt, Guid? id = null, DateTime? createdAt = null)
    {
        var email = $"pending-{Guid.NewGuid():N}@synthetic.invalid";
        return new Usuario
        {
            Id = id ?? Guid.NewGuid(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = false,
            Nome = "Cadastro pendente",
            AccessEnabled = true,
            PendingInvitation = false,
            PendingSignup = true,
            SignupRequestedAtUtc = requestedAt,
            SignupCreatedAtUtc = createdAt ?? requestedAt,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
    }

    private static Usuario NormalUser()
    {
        var email = $"owner-{Guid.NewGuid():N}@synthetic.invalid";
        return new Usuario
        {
            Id = Guid.NewGuid(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            Nome = "Responsável da empresa",
            AccessEnabled = true,
            PendingSignup = false,
            SignupCreatedAtUtc = null,
            SignupRequestedAtUtc = null,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
    }

    private static AccountLink SignupLink(Usuario user, DateTime expiresAt, string? token = null) => new()
    {
        UserId = user.Id,
        TokenHash = AccountSecrets.Hash(token ?? AccountSecrets.Create())!,
        SecurityStamp = user.SecurityStamp!,
        Purpose = "cadastro",
        ExpiresAt = expiresAt
    };

    private static AccountMessageJob MessageJob(Usuario user, AccountMessageKind kind,
        AccountMessageStatus status, DateTime now, int attempts = 0) => new()
        {
            UserId = user.Id,
            Kind = kind,
            Status = status,
            AttemptCount = attempts,
            CreatedAtUtc = now.AddDays(-8),
            NextAttemptAtUtc = now.AddDays(-8),
            SentAtUtc = status is AccountMessageStatus.Sent or AccountMessageStatus.Captured ? now : null
        };

    private static AccountMessageAttempt Attempt(AccountMessageJob job, AccountLink link, DateTime now,
        AccountMessageOutcome outcome = AccountMessageOutcome.Aceita) => new()
        {
            JobId = job.Id,
            Kind = job.Kind,
            Generation = 1,
            AccountLinkId = link.Id,
            Outcome = outcome,
            ReservedAtUtc = now.AddMinutes(-1),
            FinishedAtUtc = outcome == AccountMessageOutcome.Reservada ? null : now
        };

    private static Task<DateTime> DatabaseNowAsync(AppDbContext db) =>
        db.Database.SqlQuery<DateTime>($"SELECT now() AS \"Value\"").SingleAsync();

    private sealed class TestContextFactory(string connectionString) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString).Options);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class BarrierEmailTransport(AccountMessageOutcome outcome) : IEmailTransport
    {
        public TaskCompletionSource<EmailMessage> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
        {
            return SendCoreAsync(message, ct);
        }

        private async Task<EmailTransportResult> SendCoreAsync(EmailMessage message, CancellationToken ct)
        {
            Entered.TrySetResult(message);
            await Release.Task.WaitAsync(ct);
            return new EmailTransportResult(outcome);
        }
    }
}
