using System.Collections.Concurrent;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class AccountMessageQueueTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Start = new(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed record TransportCall(EmailMessage Message, string IdempotencyKey);

    private sealed class RecordingTransport(AccountMessageOutcome outcome) : IEmailTransport
    {
        private readonly ConcurrentQueue<TransportCall> calls = new();
        public IReadOnlyCollection<TransportCall> Calls => calls.ToArray();

        public Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
        {
            calls.Enqueue(new(message, idempotencyKey));
            return Task.FromResult(new EmailTransportResult(outcome,
                outcome == AccountMessageOutcome.Aceita ? "provider_123" : null));
        }
    }

    private sealed class BarrierTransport(AccountMessageOutcome outcome) : IEmailTransport
    {
        public TaskCompletionSource<TransportCall> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
        {
            Entered.TrySetResult(new(message, idempotencyKey));
            await Release.Task.WaitAsync(ct);
            return new(outcome, "provider_123");
        }
    }

    private sealed class CrashTransport : IEmailTransport
    {
        public CancellationTokenSource? ProcessCancellation { get; set; }
        public ConcurrentQueue<TransportCall> Calls { get; } = new();

        public Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
        {
            Calls.Enqueue(new(message, idempotencyKey));
            ProcessCancellation?.Cancel();
            return Task.FromException<EmailTransportResult>(new OperationCanceledException(ct));
        }
    }

    private TestApi Api(MutableClock clock, IEmailTransport transport, bool enabled = true, string? connectionString = null)
    {
        connectionString ??= Fixture.ConnectionString;
        return new TestApi(connectionString, services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IEmailTransport>();
            services.AddSingleton(transport);
            services.Configure<AccountEmailOptions>(options =>
            {
                options.AccountMessages = enabled;
                options.Transport = "local";
                options.AppName = "Agendamentos";
                options.Sender = "no-reply@synthetic.invalid";
                options.FrontendOrigin = "http://localhost";
                options.SyntheticRecipientDomain = "synthetic.invalid";
            });
        });
    }

    private async Task<(Guid Id, string Email)> UserAsync(TestApi api, bool confirmed = true,
        bool enabled = true, bool pendingInvitation = false, string? email = null)
    {
        email ??= $"account-{Guid.NewGuid():N}@synthetic.invalid";
        await using var scope = api.Services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<AccountProvisioner>();
        var result = await provisioner.CreateAsync(email, "Conta da fila",
            () => Task.FromResult(TestApi.Password()), CancellationToken.None);
        await using var db = Fixture.CreateContext();
        var user = await db.Users.SingleAsync(x => x.Id == result.User.Id);
        user.EmailConfirmed = confirmed;
        user.AccessEnabled = enabled;
        user.PendingInvitation = pendingInvitation;
        await db.SaveChangesAsync();
        return (user.Id, email);
    }

    private static async Task<bool> EnqueueAsync(TestApi api, Guid userId, AccountMessageKind kind)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountMessageQueue>()
            .EnqueueAsync(userId, kind, CancellationToken.None);
    }

    private static async Task<int> DispatchAsync(TestApi api, int limit = 1, CancellationToken ct = default)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountMessageDispatcher>().ProcessDueAsync(limit, ct);
    }

    private async Task<int> JobCountAsync()
    {
        await using var db = Fixture.CreateContext();
        return await db.Set<AccountMessageJob>().CountAsync();
    }

    private static string TokenFrom(EmailMessage message)
    {
        var marker = "token=";
        var start = message.Body.LastIndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var rest = message.Body[start..];
        var end = rest.IndexOfAny([' ', '\n', '\r']);
        return Uri.UnescapeDataString(end < 0 ? rest : rest[..end]);
    }

    [Fact]
    public async Task DisabledFeatureCreatesNoJobsAndDoesNotCallTransport()
    {
        var clock = new MutableClock(Start);
        var transport = new RecordingTransport(AccountMessageOutcome.Aceita);
        await using var api = Api(clock, transport, enabled: false);
        var account = await UserAsync(api);

        Assert.False(api.Services.GetRequiredService<IOptions<AccountEmailOptions>>().Value.AccountMessages);
        Assert.False(await EnqueueAsync(api, account.Id, AccountMessageKind.VerificacaoEmail));
        Assert.Equal(0, await DispatchAsync(api, 10));
        Assert.Equal(0, await JobCountAsync());
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task LocalCapturePersistsOnlyAttemptAndLinkHashMetadata()
    {
        var clock = new MutableClock(Start);
        var transport = new RecordingTransport(AccountMessageOutcome.Capturada);
        await using var api = Api(clock, transport);
        var account = await UserAsync(api, confirmed: false);
        Assert.True(await EnqueueAsync(api, account.Id, AccountMessageKind.VerificacaoEmail));

        Assert.Equal(1, await DispatchAsync(api));

        var call = Assert.Single(transport.Calls);
        Assert.Equal(account.Email, call.Message.Recipient);
        Assert.Equal("no-reply@synthetic.invalid", call.Message.Sender);
        Assert.Equal("Agendamentos — Confirme seu e-mail", call.Message.Subject);
        Assert.Contains("http://localhost/#/verificar-email?token=", call.Message.Body);
        var token = TokenFrom(call.Message);
        Assert.Matches("^[A-F0-9]{64}$", token);

        await using var db = Fixture.CreateContext();
        var job = await db.Set<AccountMessageJob>().SingleAsync();
        var attempt = await db.Set<AccountMessageAttempt>().SingleAsync();
        var capture = await db.Set<AccountMessageCapture>().SingleAsync();
        var link = await db.AccountLinks.SingleAsync();
        Assert.Equal(AccountMessageStatus.Captured, job.Status);
        Assert.Equal(1, job.AttemptCount);
        Assert.Null(job.CurrentAttemptId);
        Assert.Equal(AccountMessageOutcome.Capturada, attempt.Outcome);
        Assert.Equal(attempt.Id.ToString("N"), call.IdempotencyKey);
        Assert.Equal(attempt.Id, capture.AttemptId);
        Assert.Equal(attempt.AccountLinkId, link.Id);
        Assert.Equal("verificacao", link.Purpose);
        Assert.Equal(AccountSecrets.Hash(token), link.TokenHash);
        Assert.NotEqual(token, link.TokenHash);
        Assert.Null(attempt.ProviderMessageId);
        Assert.Null(attempt.FailureCode);
        var persisted = JsonSerializer.Serialize(new { job, attempt, capture, link });
        Assert.DoesNotContain(token, persisted, StringComparison.Ordinal);
        Assert.Empty(await db.LocalInboxEntries.ToArrayAsync());
    }

    [Fact]
    public async Task EnqueueRequiresEligibleAccountAndSyntheticRecipientAtQueueAndDispatch()
    {
        var clock = new MutableClock(Start);
        var transport = new RecordingTransport(AccountMessageOutcome.Aceita);
        await using var api = Api(clock, transport);
        var realAddress = await UserAsync(api, email: $"account-{Guid.NewGuid():N}@example.test");
        var unverified = await UserAsync(api, confirmed: false);
        var invited = await UserAsync(api, pendingInvitation: true);
        var disabled = await UserAsync(api, enabled: false);

        Assert.False(await EnqueueAsync(api, realAddress.Id, AccountMessageKind.VerificacaoEmail));
        Assert.False(await EnqueueAsync(api, unverified.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.False(await EnqueueAsync(api, invited.Id, AccountMessageKind.VerificacaoEmail));
        Assert.False(await EnqueueAsync(api, disabled.Id, AccountMessageKind.VerificacaoEmail));
        Assert.False(await EnqueueAsync(api, Guid.NewGuid(), AccountMessageKind.VerificacaoEmail));
        Assert.Equal(0, await JobCountAsync());

        var dispatchedAccount = await UserAsync(api);
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Id == dispatchedAccount.Id);
            user.Email = $"changed-{Guid.NewGuid():N}@example.test";
            db.Set<AccountMessageJob>().Add(new AccountMessageJob
            {
                UserId = user.Id,
                Kind = AccountMessageKind.VerificacaoEmail,
                Status = AccountMessageStatus.Queued,
                CreatedAtUtc = clock.Now.UtcDateTime,
                NextAttemptAtUtc = clock.Now.UtcDateTime
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, await DispatchAsync(api));
        await using var evidence = Fixture.CreateContext();
        var cancelled = await evidence.Set<AccountMessageJob>().SingleAsync();
        Assert.Equal(AccountMessageStatus.Cancelled, cancelled.Status);
        Assert.Equal(0, cancelled.AttemptCount);
        Assert.Empty(await evidence.Set<AccountMessageAttempt>().ToArrayAsync());
        Assert.Empty(await evidence.AccountLinks.ToArrayAsync());
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task ConcurrentInstancesCoalesceQueuedAndSendingJobsAndEnforceAccountLimits()
    {
        var clock = new MutableClock(Start);
        var transport = new RecordingTransport(AccountMessageOutcome.Capturada);
        var connectionString = Fixture.ConnectionString;
        await using var first = Api(clock, transport, connectionString: connectionString);
        await using var second = Api(clock, transport, connectionString: connectionString);
        var account = await UserAsync(first);

        var concurrent = await Task.WhenAll(
            EnqueueAsync(first, account.Id, AccountMessageKind.RecuperacaoSenha),
            EnqueueAsync(second, account.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.Equal(1, concurrent.Count(x => x));
        Assert.Equal(1, await JobCountAsync());
        Assert.True(await EnqueueAsync(second, account.Id, AccountMessageKind.SenhaAlterada));
        Assert.Equal(2, await DispatchAsync(first, 10));

        clock.Now = Start.AddSeconds(59);
        Assert.False(await EnqueueAsync(second, account.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.Equal(2, await JobCountAsync());

        clock.Now = Start.AddSeconds(61);
        Assert.True(await EnqueueAsync(second, account.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.Equal(1, await DispatchAsync(second));
        clock.Now = Start.AddSeconds(122);
        Assert.True(await EnqueueAsync(first, account.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.Equal(1, await DispatchAsync(first));
        clock.Now = Start.AddSeconds(183);
        Assert.False(await EnqueueAsync(second, account.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.Equal(4, await JobCountAsync());

        clock.Now = Start.AddHours(1).AddSeconds(1);
        Assert.True(await EnqueueAsync(first, account.Id, AccountMessageKind.RecuperacaoSenha));
        Assert.Equal(5, await JobCountAsync());
        Assert.Equal(4, transport.Calls.Count);
    }

    [Fact]
    public async Task ThreeTransportFailuresUseOneAndFiveMinuteBackoffThenFail()
    {
        var clock = new MutableClock(Start);
        var transport = new RecordingTransport(AccountMessageOutcome.Falhou);
        await using var api = Api(clock, transport);
        var account = await UserAsync(api);
        Assert.True(await EnqueueAsync(api, account.Id, AccountMessageKind.RecuperacaoSenha));

        Assert.Equal(1, await DispatchAsync(api));
        await AssertJobAsync(AccountMessageStatus.Queued, 1, Start.AddMinutes(1), "TRANSPORT_FAILED");
        clock.Now = Start.AddMinutes(1);
        Assert.Equal(1, await DispatchAsync(api));
        await AssertJobAsync(AccountMessageStatus.Queued, 2, Start.AddMinutes(6), "TRANSPORT_FAILED");
        clock.Now = Start.AddMinutes(6);
        Assert.Equal(1, await DispatchAsync(api));
        await AssertJobAsync(AccountMessageStatus.Failed, 3, null, "TRANSPORT_FAILED");

        Assert.Equal(3, transport.Calls.Count);
        await using var db = Fixture.CreateContext();
        var attempts = await db.Set<AccountMessageAttempt>().OrderBy(x => x.Generation).ToArrayAsync();
        Assert.Equal(new[] { 1, 2, 3 }, attempts.Select(x => x.Generation));
        Assert.All(attempts, attempt => Assert.Equal(AccountMessageOutcome.Falhou, attempt.Outcome));
        Assert.All(await db.AccountLinks.ToArrayAsync(), link => Assert.True(link.ExpiresAt <= clock.Now.UtcDateTime));
    }

    [Fact]
    public async Task ThreeCommittedCrashReservationsExhaustBudgetWithoutFourthSendOrLink()
    {
        var clock = new MutableClock(Start);
        var transport = new CrashTransport();
        await using var api = Api(clock, transport);
        var account = await UserAsync(api);
        Assert.True(await EnqueueAsync(api, account.Id, AccountMessageKind.RecuperacaoSenha));

        for (var reservation = 1; reservation <= 3; reservation++)
        {
            using var processCancellation = new CancellationTokenSource();
            transport.ProcessCancellation = processCancellation;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DispatchAsync(api, ct: processCancellation.Token));
            await using var db = Fixture.CreateContext();
            var job = await db.Set<AccountMessageJob>().SingleAsync();
            Assert.Equal(AccountMessageStatus.Sending, job.Status);
            Assert.Equal(reservation, job.AttemptCount);
            Assert.NotNull(job.CurrentAttemptId);
            Assert.True(job.LeaseUntilUtc > clock.Now.UtcDateTime);
            clock.Now = clock.Now.AddMinutes(3);
        }

        transport.ProcessCancellation = null;
        Assert.Equal(1, await DispatchAsync(api));
        Assert.Equal(3, transport.Calls.Count);
        await using var evidence = Fixture.CreateContext();
        var failed = await evidence.Set<AccountMessageJob>().SingleAsync();
        Assert.Equal(AccountMessageStatus.Failed, failed.Status);
        Assert.Equal(3, failed.AttemptCount);
        Assert.Equal("ORCAMENTO_ESGOTADO", failed.FailureCode);
        Assert.Null(failed.CurrentAttemptId);
        Assert.Null(failed.LeaseUntilUtc);
        var attempts = await evidence.Set<AccountMessageAttempt>().OrderBy(x => x.Generation).ToArrayAsync();
        Assert.Equal(3, attempts.Length);
        Assert.All(attempts, attempt => Assert.Equal(AccountMessageOutcome.Substituida, attempt.Outcome));
        Assert.Equal(3, await evidence.AccountLinks.CountAsync());
        Assert.All(await evidence.AccountLinks.ToArrayAsync(), link => Assert.True(link.ExpiresAt <= clock.Now.UtcDateTime));
        Assert.Empty(await evidence.Set<AccountMessageCapture>().ToArrayAsync());
    }

    [Theory]
    [InlineData(AccountMessageOutcome.Aceita)]
    [InlineData(AccountMessageOutcome.Falhou)]
    public async Task LateWorkerOutcomeCannotChangeReplacementJobOrLink(AccountMessageOutcome lateOutcome)
    {
        var clock = new MutableClock(Start);
        var delayed = new BarrierTransport(lateOutcome);
        var completed = new RecordingTransport(AccountMessageOutcome.Aceita);
        await using var workerA = Api(clock, delayed);
        await using var workerB = Api(clock, completed);
        var account = await UserAsync(workerA);
        Assert.True(await EnqueueAsync(workerA, account.Id, AccountMessageKind.RecuperacaoSenha));

        var workerATask = DispatchAsync(workerA);
        var firstCall = await delayed.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            Assert.False(await EnqueueAsync(workerB, account.Id, AccountMessageKind.RecuperacaoSenha));
            Assert.Equal(1, await JobCountAsync());
            clock.Now = Start.AddMinutes(3);
            Assert.Equal(1, await DispatchAsync(workerB));
            Assert.Single(completed.Calls);
        }
        finally
        {
            delayed.Release.TrySetResult();
        }
        Assert.Equal(1, await workerATask);

        await using var evidence = Fixture.CreateContext();
        var job = await evidence.Set<AccountMessageJob>().SingleAsync();
        var attempts = await evidence.Set<AccountMessageAttempt>().OrderBy(x => x.Generation).ToArrayAsync();
        var links = await evidence.AccountLinks.OrderBy(x => x.ExpiresAt).ToArrayAsync();
        Assert.Equal(AccountMessageStatus.Sent, job.Status);
        Assert.Equal(2, job.AttemptCount);
        Assert.Null(job.CurrentAttemptId);
        Assert.Null(job.LeaseUntilUtc);
        Assert.Equal(lateOutcome, attempts[0].Outcome);
        Assert.Equal(AccountMessageOutcome.Aceita, attempts[1].Outcome);
        Assert.Equal(attempts[0].Id.ToString("N"), firstCall.IdempotencyKey);
        Assert.Equal(attempts[1].Id.ToString("N"), Assert.Single(completed.Calls).IdempotencyKey);
        Assert.Equal(attempts[0].AccountLinkId, links[0].Id);
        Assert.Equal(attempts[1].AccountLinkId, links[1].Id);
        Assert.True(links[0].ExpiresAt <= clock.Now.UtcDateTime);
        Assert.True(links[1].ExpiresAt > clock.Now.UtcDateTime);
        Assert.Equal(lateOutcome == AccountMessageOutcome.Falhou ? "TRANSPORT_FAILED" : null, attempts[0].FailureCode);
    }

    [Fact]
    public async Task ReservationIsCommittedAndNoTransactionIsOpenDuringTransport()
    {
        var clock = new MutableClock(Start);
        var transport = new InspectingTransport(Fixture.ConnectionString);
        var builder = new NpgsqlConnectionStringBuilder(Fixture.ConnectionString)
        {
            ApplicationName = $"account-message-{Guid.NewGuid():N}"
        };
        transport.ApplicationName = builder.ApplicationName;
        await using var api = Api(clock, transport, connectionString: builder.ConnectionString);
        var account = await UserAsync(api);
        Assert.True(await EnqueueAsync(api, account.Id, AccountMessageKind.VerificacaoEmail));

        Assert.Equal(1, await DispatchAsync(api));

        Assert.True(transport.ObservedCommittedReservation);
        Assert.False(transport.ObservedOpenTransaction);
    }

    [Fact]
    public async Task AccountMessageMigrationRefusesRollbackToCompanyBookingExceptionAndPreservesTables()
    {
        const string accountMessageMigration = "20261104191048_AddAccountMessageQueue";
        const string previousMigration = "20261017204052_AddCompanyBookingExceptionProposals";
        var connectionString = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString).Options);

        await db.GetService<IMigrator>().MigrateAsync(accountMessageMigration);
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(accountMessageMigration, applied[^1]);

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            db.GetService<IMigrator>().MigrateAsync(previousMigration));

        Assert.Contains("Conta", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(applied, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(3, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value"
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_name IN ('AccountMessageJobs', 'AccountMessageAttempts', 'AccountMessageCaptures')
            """).SingleAsync());
    }

    private sealed class InspectingTransport(string connectionString) : IEmailTransport
    {
        public string ApplicationName { get; set; } = "";
        public bool ObservedCommittedReservation { get; private set; }
        public bool ObservedOpenTransaction { get; private set; }

        public async Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(ct);
            await using var command = new NpgsqlCommand("""
                SELECT count(*)
                FROM pg_stat_activity
                WHERE application_name = @application_name
                  AND pid <> pg_backend_pid()
                  AND xact_start IS NOT NULL
                """, connection);
            command.Parameters.AddWithValue("application_name", ApplicationName);
            ObservedOpenTransaction = (long)(await command.ExecuteScalarAsync(ct))! > 0;

            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connectionString).Options);
            var reservation = await db.Set<AccountMessageJob>().SingleAsync(ct);
            ObservedCommittedReservation = reservation.Status == AccountMessageStatus.Sending &&
                reservation.AttemptCount == 1 && reservation.CurrentAttemptId is not null;
            return new(AccountMessageOutcome.Aceita, "provider_123");
        }
    }

    private async Task AssertJobAsync(AccountMessageStatus status, int attemptCount, DateTimeOffset? nextAttempt,
        string failureCode)
    {
        await using var db = Fixture.CreateContext();
        var job = await db.Set<AccountMessageJob>().SingleAsync();
        Assert.Equal(status, job.Status);
        Assert.Equal(attemptCount, job.AttemptCount);
        if (nextAttempt is DateTimeOffset expectedNextAttempt)
            Assert.Equal(expectedNextAttempt.UtcDateTime, job.NextAttemptAtUtc);
        Assert.Equal(failureCode, job.FailureCode);
    }
}
