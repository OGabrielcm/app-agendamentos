using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.AI;

public sealed class AgendaAssistantService(IDbContextFactory<AppDbContext> factory,
    AgendaClock agendaClock, TimeProvider time, IAgendaAssistantModel model,
    AgendaAssistantQuota quota, IOptions<AgendaAssistantOptions> options)
{
    private sealed record Snapshot(string Fingerprint, IReadOnlyList<AgendaAssistantFact> Facts);
    public bool Enabled => options.Value.Enabled;

    public async Task<AgendaAssistantResult> QueryAsync(AgendaAssistantCredential credential, AgendaAssistantInput input, CancellationToken ct)
    {
        Validate(input);
        if (!Enabled) throw AgendaAssistantGrounding.Unavailable();
        using var lease = quota.Enter(credential.Actor);
        var queriedAt = time.GetUtcNow();
        var snapshot = await ReadAsync(credential, input, ct);
        var selections = await model.OrganizeAsync(snapshot.Facts, ct);
        var lines = AgendaAssistantGrounding.Render(snapshot.Facts, selections);
        var current = await ReadAsync(credential, input, ct);
        if (snapshot.Fingerprint != current.Fingerprint)
            throw new BusinessException(409, "IA_AGENDA_ALTERADA",
                "A agenda ou o acesso mudou durante a consulta. Atualize e consulte novamente.");
        return new(agendaClock.ZoneId, queriedAt, input.Intent!.Value.ToString(), snapshot.Facts, lines);
    }

    public static void Validate(AgendaAssistantInput input)
    {
        if (input.Intent is null || !Enum.IsDefined(input.Intent.Value) || input.From is null || input.To is null ||
            input.To < input.From || input.To.Value.DayNumber - input.From.Value.DayNumber > 6)
            throw BusinessException.Invalid();
        if (input.Intent == AgendaAssistantIntent.ResumoAgenda)
        {
            if (input.WindowStart is not null || input.WindowEnd is not null || input.MinimumMinutes is not null)
                throw BusinessException.Invalid();
            return;
        }
        if (input.WindowStart is null || input.WindowEnd is null || input.WindowStart >= input.WindowEnd ||
            input.WindowStart.Value.Ticks % TimeSpan.TicksPerMinute != 0 ||
            input.WindowEnd.Value.Ticks % TimeSpan.TicksPerMinute != 0 || input.MinimumMinutes is null or < 1 or > 1439)
            throw BusinessException.Invalid();
    }

    private async Task<Snapshot> ReadAsync(AgendaAssistantCredential credential, AgendaAssistantInput input, CancellationToken ct)
    {
        var actor = credential.Actor;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var account = await db.Users.AsNoTracking().Where(x => x.Id == actor)
            .Select(x => new { x.AccessEnabled, x.PendingInvitation, x.SecurityStamp, x.CanManageUsers }).SingleOrDefaultAsync(ct);
        var authenticationTime = time.GetUtcNow();
        if (account is null || !account.AccessEnabled || account.PendingInvitation ||
            account.SecurityStamp != credential.SecurityStamp || account.CanManageUsers != credential.CanManageUsers ||
            credential.ExpiresAtUnixSeconds is long expiry && expiry <= authenticationTime.ToUnixTimeSeconds())
            throw AgendaAssistantCredential.Unauthorized();
        if (credential.SessionId is Guid sessionId && !await db.BrowserSessions.AsNoTracking().AnyAsync(x =>
                x.Id == sessionId && x.UserId == actor && x.RevokedAt == null &&
                x.ExpiresAt > authenticationTime.UtcDateTime && x.SecurityStamp == account.SecurityStamp, ct))
            throw AgendaAssistantCredential.Unauthorized();
        var memberships = await db.VinculosEmpresa.AsNoTracking().Where(x => x.UsuarioId == actor &&
                x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo && x.AcceptedInvitationId != null)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.EmpresaId, x.AcceptedInvitationId }).ToListAsync(ct);
        var owned = await db.Empresas.AsNoTracking().Where(x => x.ProprietarioId == actor)
            .OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct);
        var accessibleCompanies = memberships.Select(x => x.EmpresaId).Concat(owned).ToHashSet();
        var rows = await db.ContextBookings.AsNoTracking().Where(x => x.ProfessionalId == actor &&
                x.Date >= input.From!.Value && x.Date <= input.To!.Value)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.PersonalOwnerId, x.CompanyId, x.Date, x.StartTime, x.EndTime, x.Status })
            .Take(2049).ToListAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        var holds = await db.BookingChangeProposals.AsNoTracking().Where(x => x.ProfessionalId == actor &&
                x.Date >= input.From!.Value && x.Date <= input.To!.Value &&
                x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.Date, x.StartTime, x.EndTime, x.ExpiresAtUtc })
            .Take(2049).ToListAsync(ct);
        var invitationIds = memberships.Select(x => x.AcceptedInvitationId!.Value).ToArray();
        var periods = await db.ContractedPeriods.AsNoTracking().Where(x => invitationIds.Contains(x.InvitationId) &&
                x.Invitation.Status == InvitationStatus.Accepted)
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.DayOfWeek, x.StartsAt, x.EndsAt })
            .Take(2049).ToListAsync(ct);
        if (rows.Count > 2048 || holds.Count > 2048 || periods.Count > 2048) throw TooLarge();
        var facts = new List<AgendaAssistantFact>();
        var localNow = agendaClock.LocalNow;
        for (var day = input.From!.Value; ; day = day.AddDays(1))
        {
            if (input.Intent == AgendaAssistantIntent.ResumoAgenda)
            {
                var visible = rows.Where(x => x.Date == day && (x.PersonalOwnerId == actor ||
                    x.CompanyId is Guid company && accessibleCompanies.Contains(company))).ToArray();
                facts.Add(new($"f{facts.Count + 1}", "resumo", day,
                    Scheduled: visible.Count(x => x.Status == ContextBookingStatus.Agendado),
                    Completed: visible.Count(x => x.Status == ContextBookingStatus.Concluido),
                    Cancelled: visible.Count(x => x.Status == ContextBookingStatus.Cancelado),
                    NoShow: visible.Count(x => x.Status == ContextBookingStatus.NaoCompareceu)));
            }
            else
            {
                var start = input.WindowStart!.Value;
                var end = input.WindowEnd!.Value;
                var localStart = day.ToDateTime(start);
                var localEnd = day.ToDateTime(end);
                if (agendaClock.Zone.IsInvalidTime(localStart) || agendaClock.Zone.IsInvalidTime(localEnd) ||
                    agendaClock.Zone.IsAmbiguousTime(localStart) || agendaClock.Zone.IsAmbiguousTime(localEnd))
                    throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha uma janela válida no fuso da agenda.");
                for (var minute = localStart; minute < localEnd; minute = minute.AddMinutes(1))
                    if (agendaClock.Zone.IsInvalidTime(minute) || agendaClock.Zone.IsAmbiguousTime(minute))
                        throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha uma janela válida no fuso da agenda.");
                var blocked = rows.Where(x => x.Date == day && x.Status != ContextBookingStatus.Cancelado)
                    .Select(x => (Start: x.StartTime, End: x.EndTime))
                    .Concat(holds.Where(x => x.Date == day).Select(x => (Start: x.StartTime, End: x.EndTime)))
                    .Concat(periods.Where(x => x.DayOfWeek == (int)day.DayOfWeek)
                        .Select(x => (Start: x.StartsAt, End: x.EndsAt)));
                var gaps = FreeWindows(day, start, end, input.MinimumMinutes!.Value, blocked, localNow);
                if (gaps.Count == 0) facts.Add(new($"f{facts.Count + 1}", "sem_lacunas", day));
                foreach (var gap in gaps) facts.Add(new($"f{facts.Count + 1}", "livre", day, gap.Start, gap.End));
            }
            if (facts.Count > 64) throw TooLarge();
            if (day == input.To!.Value) break;
        }
        var serialized = JsonSerializer.Serialize(new { account, memberships, owned, rows, holds, periods, facts });
        return new(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serialized))), facts);
    }

    public static IReadOnlyList<(TimeOnly Start, TimeOnly End)> FreeWindows(DateOnly day,
        TimeOnly start, TimeOnly end, int minimumMinutes, IEnumerable<(TimeOnly Start, TimeOnly End)> blocked,
        DateTime localNow)
    {
        var result = new List<(TimeOnly, TimeOnly)>();
        if (day < DateOnly.FromDateTime(localNow)) return result;
        var cursor = start;
        if (day == DateOnly.FromDateTime(localNow))
        {
            var futureMinute = (localNow.TimeOfDay.Ticks / TimeSpan.TicksPerMinute + 1) * TimeSpan.TicksPerMinute;
            if (futureMinute >= end.Ticks) return result;
            cursor = new TimeOnly(Math.Max(cursor.Ticks, futureMinute));
        }
        foreach (var block in blocked.Where(x => x.End > cursor && x.Start < end).OrderBy(x => x.Start))
        {
            var limit = block.Start < end ? block.Start : end;
            if (limit.Ticks - cursor.Ticks >= minimumMinutes * TimeSpan.TicksPerMinute)
                result.Add((cursor, limit));
            if (block.End > cursor) cursor = block.End;
            if (cursor >= end) break;
        }
        if (end.Ticks - cursor.Ticks >= minimumMinutes * TimeSpan.TicksPerMinute) result.Add((cursor, end));
        return result;
    }

    private static BusinessException TooLarge() => new(400, "IA_INTERVALO_GRANDE",
        "Há muitos fatos neste intervalo. Escolha menos dias para consultar a IA.");
}
