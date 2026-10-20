using System.Data;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agendamentos.Api.Accounts;

public sealed class SignupCleanup(IDbContextFactory<AppDbContext> contexts,
    IOptions<SignupOptions> options)
{
    private const int SignupLifetimeDays = 7;
    private const int MaximumBatchSize = 100;

    public async Task<int> ProcessAsync(int limit, CancellationToken ct)
    {
        if (!options.Value.Enabled) return 0;
        if (limit is < 1 or > MaximumBatchSize) throw new ArgumentOutOfRangeException(nameof(limit));

        var processed = 0;
        Guid? after = null;
        while (true)
        {
            await using var selection = await contexts.CreateDbContextAsync(ct);
            var selectedAt = await DatabaseNowAsync(selection, ct);
            var cutoff = selectedAt.AddDays(-SignupLifetimeDays);
            var query = selection.Users.AsNoTracking()
                .Where(user => user.PendingSignup && user.SignupRequestedAtUtc <= cutoff);
            if (after is Guid previous) query = query.Where(user => user.Id.CompareTo(previous) > 0);
            var ids = await query.OrderBy(user => user.Id).Select(user => user.Id).Take(limit).ToArrayAsync(ct);
            foreach (var id in ids)
            {
                ct.ThrowIfCancellationRequested();
                try { if (await ProcessAccountAsync(id, ct)) processed++; }
                catch (Exception error) when (MustRetryNextCycle(error)) { }
            }
            if (ids.Length < limit) break;
            after = ids[^1];
        }
        return processed;
    }

    private async Task<bool> ProcessAccountAsync(Guid userId, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = await DatabaseNowAsync(db, ct);
        var cutoff = now.AddDays(-SignupLifetimeDays);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "AspNetUsers" WHERE "Id" = {userId} FOR UPDATE""", ct);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null || !user.PendingSignup || user.SignupRequestedAtUtc is null ||
            user.SignupRequestedAtUtc > cutoff)
            return false;

        await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "AccountMessageJobs"
            WHERE "UserId" = {userId}
            ORDER BY "Id"
            FOR UPDATE
            """).ToListAsync(ct);
        var jobs = await db.Set<AccountMessageJob>()
            .Where(job => job.UserId == userId)
            .OrderBy(job => job.Id)
            .ToListAsync(ct);

        var hasHistory = await HasAuditHistoryAsync(db, userId, ct) ||
            await HasForeignKeyHistoryAsync(db, userId, ct);

        if (hasHistory)
        {
            var changed = await ExpireWithHistoryAsync(db, userId, now, jobs, ct);
            if (changed) await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return changed;
        }

        if (jobs.Any(job => !IsFinal(job.Status)))
            return false;

        var deleted = await DeleteWithoutHistoryAsync(db, userId, cutoff, jobs, ct);
        await transaction.CommitAsync(ct);
        return deleted;
    }

    private static async Task<bool> HasAuditHistoryAsync(AppDbContext db, Guid userId, CancellationToken ct) =>
        await db.AuditEvents.AnyAsync(audit =>
            audit.ActorId == userId || audit.ResourceId == userId, ct);

    private static async Task<bool> HasForeignKeyHistoryAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        var model = db.Model;
        var userEntity = model.FindEntityType(typeof(Usuario));
        var userTableName = userEntity?.GetTableName();
        if (userEntity is null || userTableName is null) return true;

        var defaultSchema = model.GetDefaultSchema() ?? "public";
        var userSchema = userEntity.GetSchema() ?? defaultSchema;
        var userTable = StoreObjectIdentifier.Table(userTableName, userEntity.GetSchema());
        var userIdProperty = userEntity.FindProperty(nameof(Usuario.Id));
        var userIdColumn = userIdProperty?.GetColumnName(userTable);
        if (userIdColumn is null) return true;

        var excludedTables = new HashSet<(string Schema, string Name)>();
        AddExcludedTable<AccountMessageJob>(model, defaultSchema, excludedTables);
        AddExcludedTable<AccountMessageAttempt>(model, defaultSchema, excludedTables);
        AddExcludedTable<AccountMessageCapture>(model, defaultSchema, excludedTables);
        AddExcludedTable<AccountLink>(model, defaultSchema, excludedTables);

        foreach (var foreignKey in model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys())
                     .Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Usuario)))
        {
            var dependentEntity = foreignKey.DeclaringEntityType;
            var dependentTableName = dependentEntity.GetTableName();
            if (dependentTableName is null) return true;

            var dependentSchema = dependentEntity.GetSchema() ?? defaultSchema;
            if (excludedTables.Contains((dependentSchema, dependentTableName))) continue;

            var dependentTable = StoreObjectIdentifier.Table(dependentTableName, dependentEntity.GetSchema());
            var dependentColumns = foreignKey.Properties
                .Select(property => property.GetColumnName(dependentTable))
                .ToArray();
            var principalColumns = foreignKey.PrincipalKey.Properties
                .Select(property => property.GetColumnName(userTable))
                .ToArray();
            if (dependentColumns.Length == 0 || dependentColumns.Length != principalColumns.Length ||
                dependentColumns.Any(column => column is null) || principalColumns.Any(column => column is null))
                return true;

            var joins = Enumerable.Range(0, dependentColumns.Length)
                .Select(index => $"d.{QuoteIdentifier(dependentColumns[index]!)} = u.{QuoteIdentifier(principalColumns[index]!)}");
            var sql = $"""
                SELECT EXISTS (
                    SELECT 1
                    FROM {QuoteIdentifier(dependentSchema)}.{QuoteIdentifier(dependentTableName)} AS d
                    JOIN {QuoteIdentifier(userSchema)}.{QuoteIdentifier(userTableName)} AS u
                      ON {string.Join(" AND ", joins)}
                    WHERE u.{QuoteIdentifier(userIdColumn)} = @signupUserId
                ) AS "Value"
                """;
            var referenced = await db.Database.SqlQueryRaw<bool>(
                    sql, new NpgsqlParameter("signupUserId", userId))
                .SingleAsync(ct);
            if (referenced) return true;
        }

        return false;
    }

    private static void AddExcludedTable<TEntity>(IModel model, string defaultSchema,
        HashSet<(string Schema, string Name)> excludedTables)
    {
        var entity = model.FindEntityType(typeof(TEntity));
        var name = entity?.GetTableName();
        if (name is not null)
            excludedTables.Add((entity!.GetSchema() ?? defaultSchema, name));
    }

    private static async Task<bool> ExpireWithHistoryAsync(AppDbContext db, Guid userId, DateTime now,
        IReadOnlyList<AccountMessageJob> jobs, CancellationToken ct)
    {
        var changed = false;
        var signupLinks = await db.AccountLinks
            .Where(link => link.UserId == userId && link.Purpose == "cadastro" && link.ExpiresAt > now)
            .ToListAsync(ct);
        foreach (var link in signupLinks)
        {
            link.ExpiresAt = now;
            changed = true;
        }

        foreach (var job in jobs.Where(job => job.Kind == AccountMessageKind.ConfirmacaoCadastro))
        {
            if (job.Status == AccountMessageStatus.Queued)
            {
                Cancel(job);
                changed = true;
            }
            else if (job.Status == AccountMessageStatus.Sending)
            {
                if (job.CurrentAttemptId is Guid attemptId)
                {
                    var attempt = await db.Set<AccountMessageAttempt>()
                        .SingleAsync(x => x.Id == attemptId && x.JobId == job.Id, ct);
                    attempt.Outcome = AccountMessageOutcome.Substituida;
                    attempt.FinishedAtUtc = now;
                    changed = true;

                    if (attempt.AccountLinkId is Guid linkId)
                    {
                        var link = signupLinks.SingleOrDefault(x => x.Id == linkId) ??
                            await db.AccountLinks.SingleOrDefaultAsync(x => x.Id == linkId, ct);
                        if (link is not null && link.ExpiresAt > now)
                        {
                            link.ExpiresAt = now;
                            changed = true;
                        }
                    }
                }

                Cancel(job);
                changed = true;
            }
        }

        return changed;
    }

    private static async Task<bool> DeleteWithoutHistoryAsync(AppDbContext db, Guid userId, DateTime cutoff,
        IReadOnlyList<AccountMessageJob> jobs, CancellationToken ct)
    {
        var jobIds = jobs.Select(job => job.Id).ToArray();
        Guid[] attemptIds = jobIds.Length == 0
            ? Array.Empty<Guid>()
            : await db.Set<AccountMessageAttempt>().AsNoTracking()
                .Where(attempt => jobIds.Contains(attempt.JobId))
                .Select(attempt => attempt.Id)
                .ToArrayAsync(ct);

        await db.Set<AccountMessageJob>()
            .Where(job => job.UserId == userId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(job => job.CurrentAttemptId, (Guid?)null)
                .SetProperty(job => job.LeaseUntilUtc, (DateTime?)null), ct);

        if (attemptIds.Length > 0)
        {
            await db.Set<AccountMessageCapture>()
                .Where(capture => attemptIds.Contains(capture.AttemptId))
                .ExecuteDeleteAsync(ct);
            await db.Set<AccountMessageAttempt>()
                .Where(attempt => attemptIds.Contains(attempt.Id))
                .ExecuteDeleteAsync(ct);
        }

        if (jobIds.Length > 0)
            await db.Set<AccountMessageJob>().Where(job => jobIds.Contains(job.Id)).ExecuteDeleteAsync(ct);

        await db.AccountLinks.Where(link => link.UserId == userId).ExecuteDeleteAsync(ct);
        var deleted = await db.Users
            .Where(user => user.Id == userId && user.PendingSignup &&
                user.SignupRequestedAtUtc != null && user.SignupRequestedAtUtc <= cutoff)
            .ExecuteDeleteAsync(ct);
        return deleted == 1;
    }

    private static void Cancel(AccountMessageJob job)
    {
        job.Status = AccountMessageStatus.Cancelled;
        job.CurrentAttemptId = null;
        job.LeaseUntilUtc = null;
    }

    private static bool IsFinal(AccountMessageStatus status) =>
        status is AccountMessageStatus.Sent or AccountMessageStatus.Captured or
            AccountMessageStatus.Failed or AccountMessageStatus.Cancelled;

    private static async Task<DateTime> DatabaseNowAsync(AppDbContext db, CancellationToken ct) =>
        await db.Database.SqlQuery<DateTime>($"SELECT now() AS \"Value\"").SingleAsync(ct);

    private static bool MustRetryNextCycle(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres &&
                postgres.SqlState is PostgresErrorCodes.SerializationFailure or
                    PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.ForeignKeyViolation)
                return true;
        return false;
    }

    private static string QuoteIdentifier(string identifier)
    {
        using var commandBuilder = new NpgsqlCommandBuilder();
        return commandBuilder.QuoteIdentifier(identifier);
    }
}

