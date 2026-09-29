using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Companies;

public sealed class MembershipExitWorker(IDbContextFactory<AppDbContext> contexts,
    TimeProvider clock, IOptions<AgendaOptions> options,
    ILogger<MembershipExitWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await FinalizeDueAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                logger.LogWarning("Saídas aprovadas não puderam ser concluídas: {ErrorType}",
                    error.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromMinutes(1), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public async Task<int> FinalizeDueAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, zone));
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "SolicitacoesSaidaVinculo"
            WHERE "Status" = 'Approved' AND "DesiredExitDate" <= {today}
            ORDER BY "DesiredExitDate", "Id"
            FOR UPDATE SKIP LOCKED LIMIT 100
            """).ToListAsync(ct);
        if (ids.Count == 0) return 0;
        var requests = await db.MembershipExitRequests.Include(x => x.Membership)
            .Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        var completed = 0;
        foreach (var request in requests)
        {
            var membership = request.Membership;
            if (membership.Estado != EstadoVinculo.Ativo ||
                membership.Papel != PapelVinculo.Profissional) continue;
            var pending = await db.ContextBookings.AnyAsync(x =>
                x.CompanyId == membership.EmpresaId && x.ProfessionalId == membership.UsuarioId &&
                x.Status == ContextBookingStatus.Agendado && x.Date >= request.DesiredExitDate &&
                x.EndsAtUtc > now, ct);
            if (pending) continue;
            var amendments = await db.CompanyInvitations.Where(x =>
                x.CompanyId == membership.EmpresaId && x.InviteeId == membership.UsuarioId &&
                x.ReplacesInvitationId != null && x.Status == InvitationStatus.Pending).ToListAsync(ct);
            foreach (var amendment in amendments)
            {
                amendment.Status = InvitationStatus.Revoked;
                amendment.ResolvedAtUtc = now;
                db.AuditEvents.Add(new AuditEvent
                {
                    EmpresaId = membership.EmpresaId,
                    Action = "AcordoEmpresa.AlteracaoInvalidadaPelaSaida",
                    ResourceId = amendment.Id,
                    OccurredAt = now
                });
            }
            membership.Estado = EstadoVinculo.Encerrado;
            request.Status = MembershipExitStatus.Completed;
            request.CompletedAtUtc = now;
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = membership.EmpresaId,
                Action = "VinculoEmpresa.SaidaConcluidaAutomaticamente",
                ResourceId = request.Id,
                OccurredAt = now
            });
            completed++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return completed;
    }
}
