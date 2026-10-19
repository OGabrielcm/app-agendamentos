using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed class BookingProposalExpiryWorker(IDbContextFactory<AppDbContext> contexts,
    TimeProvider clock, ILogger<BookingProposalExpiryWorker> logger,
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
                logger.LogWarning("Propostas vencidas não puderam ser atualizadas: {ErrorType}",
                    error.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(30), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public async Task<int> ExpireDueAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "PropostasMudancaAtendimento"
            WHERE "Status" = 'Pending' AND "ExpiresAtUtc" <= {now}
            ORDER BY "ExpiresAtUtc", "Id"
            FOR UPDATE SKIP LOCKED LIMIT 100
            """).ToListAsync(ct);
        if (ids.Count == 0) return 0;
        var proposals = await db.BookingChangeProposals.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        foreach (var proposal in proposals)
        {
            await CustomerIdentityResolver.EnsureProjectionAsync(db, proposal.CustomerId,
                proposal.IdentityCustomerId, proposal.PersonalOwnerId, proposal.CompanyId, ct);
            proposal.Status = BookingProposalStatus.Expired;
            proposal.DecidedAtUtc = now;
            await NotificationPlanner.CancelProposalNoticeAsync(db, proposal.Id, ct);
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = proposal.CompanyId,
                Action = "PropostaAtendimento.Expirada",
                ResourceId = proposal.Id,
                OccurredAt = now
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return proposals.Count;
    }
}
