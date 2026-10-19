using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed class CompanyBookingExceptionExpiryWorker(IDbContextFactory<AppDbContext> contexts,
    TimeProvider clock, ILogger<CompanyBookingExceptionExpiryWorker> logger,
    SyntheticStagingActivity? stagingActivity = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (stagingActivity is not null) await stagingActivity.WaitForActivityAsync(stoppingToken);
                await ExpireDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                logger.LogWarning("Exceções de agenda vencidas não puderam ser atualizadas: {ErrorType}",
                    error.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(30), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public async Task<int> ExpireDueAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = CompanyBookingExceptionDigests.PersistedInstant(clock.GetUtcNow().UtcDateTime);
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "PropostasExcecaoAgenda"
            WHERE "Status" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner') AND "StartsAtUtc" <= {now}
            ORDER BY "StartsAtUtc", "Id"
            FOR UPDATE SKIP LOCKED LIMIT 100
            """).ToListAsync(ct);
        if (ids.Count == 0) return 0;
        var proposals = await db.CompanyBookingExceptionProposals.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        foreach (var proposal in proposals)
        {
            var from = proposal.Status;
            proposal.Status = CompanyBookingExceptionStatus.Expired;
            proposal.TerminalCausalAtUtc = proposal.StartsAtUtc;
            proposal.TerminalAtUtc = now;
            db.CompanyBookingExceptionDecisions.Add(new CompanyBookingExceptionDecision
            {
                ProposalId = proposal.Id,
                Kind = CompanyBookingExceptionDecisionKind.Expire,
                FactsDigest = proposal.FactsDigest,
                FromStatus = from,
                ToStatus = CompanyBookingExceptionStatus.Expired,
                CausalAtUtc = proposal.StartsAtUtc,
                RecordedAtUtc = now
            });
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = proposal.CompanyId,
                ResourceId = proposal.Id,
                Action = "ExcecaoAgenda.Expirada",
                OccurredAt = proposal.StartsAtUtc
            });
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return proposals.Count;
    }
}
