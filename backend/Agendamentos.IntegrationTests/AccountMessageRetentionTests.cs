using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Agendamentos.IntegrationTests;

public sealed class AccountMessageRetentionTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private AccountMessageRetention Retention() => new(new TestContextFactory(Fixture.ConnectionString));

    private sealed class TestContextFactory(string connectionString) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString).Options);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    [Theory]
    [InlineData(AccountMessageStatus.Sent)]
    [InlineData(AccountMessageStatus.Captured)]
    [InlineData(AccountMessageStatus.Failed)]
    [InlineData(AccountMessageStatus.Cancelled)]
    public async Task Final_job_closed_more_than_90_days_ago_is_deleted_with_attempts_and_captures(AccountMessageStatus status)
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = User();
        db.Users.Add(user);
        var job = Job(user, status, now.AddDays(-120));
        db.Set<AccountMessageJob>().Add(job);
        await db.SaveChangesAsync();
        var attempt = Attempt(job, now.AddDays(-91), "re_provider_id");
        db.Set<AccountMessageAttempt>().Add(attempt);
        await db.SaveChangesAsync();
        db.Set<AccountMessageCapture>().Add(new AccountMessageCapture { AttemptId = attempt.Id, CapturedAtUtc = now.AddDays(-91) });
        await db.SaveChangesAsync();

        Assert.True(await Retention().ProcessAsync(100, CancellationToken.None) >= 1);

        await using var evidence = Fixture.CreateContext();
        Assert.False(await evidence.Set<AccountMessageJob>().AnyAsync(x => x.Id == job.Id));
        Assert.False(await evidence.Set<AccountMessageAttempt>().AnyAsync(x => x.Id == attempt.Id));
        Assert.False(await evidence.Set<AccountMessageCapture>().AnyAsync(x => x.AttemptId == attempt.Id));
        Assert.True(await evidence.Users.AnyAsync(x => x.Id == user.Id));
    }

    [Fact]
    public async Task Job_whose_last_attempt_finished_within_90_days_is_kept()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = User();
        db.Users.Add(user);
        var job = Job(user, AccountMessageStatus.Failed, now.AddDays(-120));
        db.Set<AccountMessageJob>().Add(job);
        await db.SaveChangesAsync();
        db.Set<AccountMessageAttempt>().Add(Attempt(job, now.AddDays(-89)));
        await db.SaveChangesAsync();

        await Retention().ProcessAsync(100, CancellationToken.None);

        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.Set<AccountMessageJob>().AnyAsync(x => x.Id == job.Id));
    }

    [Fact]
    public async Task Recent_final_job_and_old_queued_job_are_kept()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = User();
        db.Users.Add(user);
        var recent = Job(user, AccountMessageStatus.Sent, now.AddDays(-30));
        var queued = Job(user, AccountMessageStatus.Queued, now.AddDays(-200));
        db.Set<AccountMessageJob>().AddRange(recent, queued);
        await db.SaveChangesAsync();

        await Retention().ProcessAsync(100, CancellationToken.None);

        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.Set<AccountMessageJob>().AnyAsync(x => x.Id == recent.Id));
        Assert.True(await evidence.Set<AccountMessageJob>().AnyAsync(x => x.Id == queued.Id));
    }

    [Fact]
    public async Task Old_job_locked_by_a_running_dispatch_is_skipped_until_the_next_cycle()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = User();
        db.Users.Add(user);
        var job = Job(user, AccountMessageStatus.Cancelled, now.AddDays(-120));
        db.Set<AccountMessageJob>().Add(job);
        await db.SaveChangesAsync();

        await using (var locker = Fixture.CreateContext())
        {
            await using var transaction = await locker.Database.BeginTransactionAsync();
            await locker.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT 1 FROM "AccountMessageJobs" WHERE "Id" = {job.Id} FOR UPDATE""");
            await Retention().ProcessAsync(100, CancellationToken.None);
            Assert.True(await Fixture.CreateContext().Set<AccountMessageJob>().AnyAsync(x => x.Id == job.Id));
            await transaction.RollbackAsync();
        }

        await Retention().ProcessAsync(100, CancellationToken.None);
        Assert.False(await Fixture.CreateContext().Set<AccountMessageJob>().AnyAsync(x => x.Id == job.Id));
    }

    [Fact]
    public async Task Batches_continue_until_every_expired_job_is_deleted()
    {
        await using var db = Fixture.CreateContext();
        var now = await DatabaseNowAsync(db);
        var user = User();
        db.Users.Add(user);
        var jobs = Enumerable.Range(0, 5).Select(i => Job(user, AccountMessageStatus.Sent, now.AddDays(-100 - i))).ToList();
        db.Set<AccountMessageJob>().AddRange(jobs);
        await db.SaveChangesAsync();

        await Retention().ProcessAsync(2, CancellationToken.None);

        await using var evidence = Fixture.CreateContext();
        var ids = jobs.Select(x => x.Id).ToArray();
        Assert.False(await evidence.Set<AccountMessageJob>().AnyAsync(x => ids.Contains(x.Id)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task Invalid_batch_size_is_rejected(int limit) =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Retention().ProcessAsync(limit, CancellationToken.None));

    [Fact]
    public void Retention_worker_is_registered_and_disabled_only_in_tests()
    {
        using var api = new TestApi(Fixture.ConnectionString);
        using var client = api.CreateClient();
        Assert.DoesNotContain(api.Services.GetServices<IHostedService>(), x => x is AccountMessageRetentionWorker);
        using var scope = api.Services.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<AccountMessageRetention>());
    }

    private static AccountMessageJob Job(Usuario user, AccountMessageStatus status, DateTime createdAt) => new()
    {
        UserId = user.Id,
        Kind = AccountMessageKind.SenhaAlterada,
        Status = status,
        AttemptCount = status == AccountMessageStatus.Queued ? 0 : 1,
        CreatedAtUtc = createdAt,
        NextAttemptAtUtc = createdAt,
        SentAtUtc = status is AccountMessageStatus.Sent or AccountMessageStatus.Captured ? createdAt : null
    };

    private static AccountMessageAttempt Attempt(AccountMessageJob job, DateTime finishedAt, string? providerId = null) => new()
    {
        JobId = job.Id,
        Kind = job.Kind,
        Generation = 1,
        Outcome = AccountMessageOutcome.Aceita,
        ProviderMessageId = providerId,
        ReservedAtUtc = finishedAt.AddMinutes(-1),
        FinishedAtUtc = finishedAt
    };

    private static Usuario User()
    {
        var email = $"retention-{Guid.NewGuid():N}@synthetic.invalid";
        return new Usuario
        {
            Id = Guid.NewGuid(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            Nome = "Retenção",
            AccessEnabled = true,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
    }

    private static Task<DateTime> DatabaseNowAsync(AppDbContext db) =>
        db.Database.SqlQuery<DateTime>($"SELECT now() AS \"Value\"").SingleAsync();
}
