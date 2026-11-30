using System.Data;
using System.Globalization;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Companies;

public sealed record CompanyAuditEntry(Guid Id, Guid? AutorId, string Autor, string Acao,
    string? Motivo, Guid? RecursoId, DateTime OcorridoEm);
public sealed record CompanyAuditPage(Guid CompanyId, string CompanyName, string TimeZoneId,
    DateTime QueriedAtUtc, IReadOnlyList<CompanyAuditEntry> Items, string? NextCursor);

public sealed class CompanyAuditService(AppDbContext db, AgendaClock agendaClock, TimeProvider clock)
{
    public async Task<CompanyAuditPage> GetAsync(Guid actor, Guid companyId, int limit, string? cursor, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var company = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == companyId && x.ProprietarioId == actor, ct) ?? throw BusinessException.NotFound();
        if (limit is < 1 or > 100) throw BusinessException.Invalid();
        var events = db.AuditEvents.AsNoTracking().Where(x => x.EmpresaId == companyId &&
            x.Action != PersonalExpenseService.CreatedAction && x.Action != PersonalExpenseService.MarkedPaidAction &&
            !CompanyPaidCycleAuditActions.All.Contains(x.Action));
        if (cursor is not null)
        {
            var (occurredAt, id) = DecodeCursor(cursor, companyId);
            events = events.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.OccurredAt, x.Id),
                ValueTuple.Create(occurredAt, id)));
        }
        var items = await (from entry in events
                           join user in db.Users.AsNoTracking() on entry.ActorId equals user.Id into actors
                           from user in actors.DefaultIfEmpty()
                           orderby entry.OccurredAt descending, entry.Id descending
                           select new CompanyAuditEntry(entry.Id, entry.ActorId,
                               entry.ActorId == null ? "Procedimento do sistema" :
                               user == null ? "Pessoa não disponível" : user.Nome,
                               entry.Action, entry.Reason, entry.ResourceId, entry.OccurredAt))
            .Take(limit + 1).ToListAsync(ct);
        string? nextCursor = null;
        if (items.Count > limit)
        {
            items.RemoveAt(limit);
            var last = items[^1];
            nextCursor = OpaqueCursor.Encode(companyId.ToString("N"),
                last.OcorridoEm.Ticks.ToString(CultureInfo.InvariantCulture), last.Id.ToString("N"));
        }
        var result = new CompanyAuditPage(company.Id, company.Nome, agendaClock.ZoneId,
            clock.GetUtcNow().UtcDateTime, items, nextCursor);
        await transaction.CommitAsync(ct);
        return result;
    }

    private static (DateTime OccurredAt, Guid Id) DecodeCursor(string cursor, Guid companyId)
    {
        var parts = OpaqueCursor.Decode(cursor, 3);
        if (!Guid.TryParseExact(parts[0], "N", out var context) || context != companyId ||
            !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks ||
            !Guid.TryParseExact(parts[2], "N", out var id)) throw BusinessException.Invalid();
        return (new DateTime(ticks, DateTimeKind.Utc), id);
    }
}
