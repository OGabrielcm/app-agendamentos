using System.Data;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Accounts;

/// <summary>
/// ADR-93 (D-3): apaga os registros técnicos de e-mail de conta (tarefas, tentativas, capturas e IDs do
/// provedor) 90 dias depois de encerrados. Só toca tarefas em estado final; o relógio é o do banco.
/// </summary>
public sealed class AccountMessageRetention(IDbContextFactory<AppDbContext> contexts)
{
    public const int RetentionDays = 90;
    private const int MaximumBatchSize = 500;

    public async Task<int> ProcessAsync(int limit, CancellationToken ct)
    {
        if (limit is < 1 or > MaximumBatchSize) throw new ArgumentOutOfRangeException(nameof(limit));
        var total = 0;
        while (true)
        {
            var deleted = await DeleteBatchAsync(limit, ct);
            total += deleted;
            if (deleted < limit) return total;
        }
    }

    private async Task<int> DeleteBatchAsync(int limit, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // FOR UPDATE reavalia o filtro de estado na versão mais nova da linha; tarefas finais não voltam a enviar.
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT j."Id" AS "Value"
            FROM "AccountMessageJobs" AS j
            WHERE j."Status" IN ('Sent', 'Captured', 'Failed', 'Cancelled')
              AND GREATEST(
                    j."CreatedAtUtc",
                    COALESCE(j."SentAtUtc", j."CreatedAtUtc"),
                    COALESCE((SELECT max(COALESCE(a."FinishedAtUtc", a."ReservedAtUtc"))
                              FROM "AccountMessageAttempts" AS a WHERE a."JobId" = j."Id"), j."CreatedAtUtc"))
                  <= clock_timestamp() - make_interval(days => {RetentionDays})
            ORDER BY j."Id"
            LIMIT {limit}
            FOR UPDATE OF j SKIP LOCKED
            """).ToListAsync(ct);
        if (ids.Count == 0)
        {
            await transaction.CommitAsync(ct);
            return 0;
        }

        var jobIds = ids.ToArray();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM "AccountMessageCaptures"
            WHERE "AttemptId" IN (SELECT "Id" FROM "AccountMessageAttempts" WHERE "JobId" = ANY({jobIds}))
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM "AccountMessageAttempts" WHERE "JobId" = ANY({jobIds})""", ct);
        var deleted = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM "AccountMessageJobs" WHERE "Id" = ANY({jobIds})""", ct);
        await transaction.CommitAsync(ct);
        return deleted;
    }
}

public sealed class AccountMessageRetentionWorker(IServiceScopeFactory scopes, SyntheticStagingActivity activity,
    TimeProvider clock, ILogger<AccountMessageRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await activity.WaitForActivityAsync(stoppingToken);
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AccountMessageRetention>().ProcessAsync(200, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogWarning("A limpeza dos registros de e-mail de conta não pôde concluir o ciclo ({ErrorType}).", error.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromDays(1), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
