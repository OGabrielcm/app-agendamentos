using System.Data;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Communications;

public interface ILocalNotificationSink
{
    Task CaptureAsync(AppDbContext db, NotificationJob job, DateTime now, CancellationToken ct);
}

public sealed class DatabaseLocalNotificationSink : ILocalNotificationSink
{
    public Task CaptureAsync(AppDbContext db, NotificationJob job, DateTime now, CancellationToken ct)
    {
        db.LocalInboxEntries.Add(new LocalInboxEntry { JobId = job.Id, CapturedAtUtc = now });
        return Task.CompletedTask;
    }
}

public sealed class LocalNotificationDispatcher(IDbContextFactory<AppDbContext> contexts,
    ILocalNotificationSink sink, TimeProvider clock)
{
    public async Task<int> ProcessDueAsync(int limit, CancellationToken ct)
    {
        var count = 0;
        for (var i = 0; i < limit; i++)
        {
            if (!await ProcessOneAsync(ct)) break;
            count++;
        }
        return count;
    }

    private async Task<bool> ProcessOneAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "NotificationJobs"
            WHERE "Status" = 'Queued' AND "NextAttemptAtUtc" <= {now}
            ORDER BY "NextAttemptAtUtc", "Id"
            FOR UPDATE SKIP LOCKED LIMIT 1
            """).ToListAsync(ct);
        if (ids.Count == 0) return false;
        var job = await db.NotificationJobs.SingleAsync(x => x.Id == ids[0], ct);
        if (!await StillRelevantAsync(db, job, now, ct))
        {
            job.Status = NotificationStatus.Cancelled;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
        var customerEmail = await db.ContextCustomers.Where(x => x.Id == job.CustomerId)
            .Select(x => x.Email).SingleAsync(ct);
        job.RecipientEmail = customerEmail;
        try
        {
            await sink.CaptureAsync(db, job, now, ct);
            job.Status = NotificationStatus.Captured;
            job.CapturedAtUtc = now;
            job.AttemptCount++;
            job.FailureCode = null;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            try { await tx.RollbackAsync(ct); }
            catch { /* Uma falha no COMMIT pode já ter encerrado a transação. */ }
            await RecordFailureAsync(job.Id, ct);
            return true;
        }
        return true;
    }

    private static async Task<bool> StillRelevantAsync(AppDbContext db, NotificationJob job,
        DateTime now, CancellationToken ct)
    {
        if (job.SeriesId is Guid seriesId)
            return await db.ContextBookings.AnyAsync(x => x.SeriesId == seriesId &&
                x.Status == ContextBookingStatus.Agendado, ct);
        var booking = await db.ContextBookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == job.BookingId, ct);
        if (booking is null || booking.StartsAtUtc != job.BookingStartsAtUtc) return false;
        if (job.Kind == NotificationKind.ChangeProposed)
            return booking.Status == ContextBookingStatus.Agendado &&
                await db.BookingChangeProposals.AnyAsync(x => x.Id == job.ProposalId &&
                    x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now &&
                    x.OriginalStartsAtUtc == booking.StartsAtUtc, ct);
        if (job.Kind == NotificationKind.Cancelled) return booking.Status == ContextBookingStatus.Cancelado;
        if (booking.Status != ContextBookingStatus.Agendado) return false;
        return job.Kind is not (NotificationKind.Reminder24Hours or NotificationKind.Reminder1Hour) ||
            booking.StartsAtUtc > now;
    }

    private async Task RecordFailureAsync(Guid id, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var job = await db.NotificationJobs.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (job is null || job.Status != NotificationStatus.Queued) return;
        job.AttemptCount++;
        job.FailureCode = "LOCAL_CAPTURE_FAILED";
        var now = clock.GetUtcNow().UtcDateTime;
        if (job.AttemptCount >= 3)
        {
            job.Status = NotificationStatus.Failed;
            db.AuditEvents.Add(new Accounts.AuditEvent
            {
                EmpresaId = job.CompanyId,
                Action = "Comunicacao.FalhaPersistente",
                ResourceId = job.Id,
                OccurredAt = now
            });
        }
        else
        {
            job.NextAttemptAtUtc = now.Add(job.AttemptCount == 1
                ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(5));
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException) return true;
            if (current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                return true;
        }
        return false;
    }
}

public sealed class LocalNotificationWorker(IServiceScopeFactory scopes,
    TimeProvider clock, ILogger<LocalNotificationWorker> logger,
    SyntheticStagingActivity? stagingActivity = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (stagingActivity is not null) await stagingActivity.WaitForActivityAsync(stoppingToken);
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                    .ProcessDueAsync(50, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogWarning("A caixa de testes não pôde processar um lote: {ErrorType}",
                    error.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(30), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
