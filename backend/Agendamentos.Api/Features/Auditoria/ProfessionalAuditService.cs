using System.Data;
using System.Globalization;
using System.Text;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Companies;

public sealed partial class ProfessionalAuditService(IDbContextFactory<AppDbContext> factory,
    AgendaClock agendaClock, TimeProvider clock)
{
    private const string Scope = "professional-operational-partial";
    private static readonly string[] InvitationActions = ["ConviteEmpresa.Criado", "ConviteEmpresa.Accepted",
        "ConviteEmpresa.Declined", "ConviteEmpresa.Revoked", "ConviteEmpresa.LinkRenovado",
        "AcordoEmpresa.AlteracaoProposta", "AcordoEmpresa.AlteracaoAceita", "AcordoEmpresa.AlteracaoRecusada",
        "AcordoEmpresa.AlteracaoRevogada", "AcordoEmpresa.AlteracaoInvalidadaPelaSaida"];
    private static readonly ProfessionalAuditCoverage Coverage = new(
        ["convites_e_alteracoes_do_acordo_atual", "criacao_de_atendimentos_com_snapshot_da_raiz_atual",
            "propostas_excecao_pontual_m2_contrato_v0_4"],
        ["transferencias_e_propostas_fora_do_contrato_m2", "demais_transicoes_e_series", "financeiro",
            "clientes_servicos_comunicacoes_e_saidas", "legado_sem_snapshot_e_eventos_desconhecidos"]);

    public async Task<ProfessionalAuditPage> GetAsync(PersonalExportCredential credential, Guid companyId,
        int limit, string? cursor, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw BusinessException.Invalid();
        ProfessionalAuditPage result;
        Guid membershipId;
        await using (var db = await factory.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var queriedAt = clock.GetUtcNow().UtcDateTime;
            var agreement = await AgreementAsync(db, credential.Actor, companyId, queriedAt, ct);
            membershipId = agreement.MembershipId;
            var continuation = cursor is null ? ((DateTime OccurredAt, Guid Id)?)null :
                DecodeCursor(cursor, credential.Actor, companyId, agreement.Root.Id);
            var events = Events(db, credential.Actor, companyId, agreement, queriedAt);
            if (await events.AnyAsync(x => x.Inconsistent, ct)) throw Inconsistent();
            var m2Events = await M2EventsAsync(db, credential.Actor, companyId, agreement, queriedAt, ct);
            if (continuation is { } after)
            {
                events = events.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.OccurredAt, x.Id),
                    ValueTuple.Create(after.OccurredAt, after.Id)));
                m2Events = m2Events.Where(x => x.OccurredAt < after.OccurredAt ||
                    x.OccurredAt == after.OccurredAt && x.Id.CompareTo(after.Id) < 0).ToList();
            }
            var rows = await events.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
                .Take(limit + 1).ToListAsync(ct);
            rows.AddRange(m2Events.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
                .Take(limit + 1));
            rows = rows.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
                .Take(limit + 1).ToList();
            string? nextCursor = null;
            if (rows.Count > limit)
            {
                rows.RemoveAt(limit);
                var last = rows[^1];
                nextCursor = WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(
                    $"1|{Scope}|{credential.Actor:N}|{companyId:N}|{agreement.Root.Id:N}|{last.OccurredAt.Ticks.ToString(CultureInfo.InvariantCulture)}|{last.Id:N}"));
            }
            result = new(Scope, companyId, agreement.Root.Id, agendaClock.ZoneId, queriedAt, Coverage,
                rows.Select(x => new ProfessionalAuditEntry(x.Id, x.Action, x.Kind, x.ResourceId,
                    credential.Actor, agreement.Root.Id, x.OccurredAt, x.AuthorCategory)).ToArray(), nextCursor);
            await transaction.CommitAsync(ct);
        }
        await using var check = await factory.CreateDbContextAsync(ct);
        await using var current = await check.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await check.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await credential.VerifyAsync(check, clock, ct);
        var verified = await AgreementAsync(check, credential.Actor, companyId, clock.GetUtcNow().UtcDateTime, ct);
        if (verified.MembershipId != membershipId || verified.Root.Id != result.AgreementInvitationId)
            throw BusinessException.NotFound();
        await current.CommitAsync(ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private static async Task<Agreement> AgreementAsync(AppDbContext db, Guid actor, Guid companyId,
        DateTime now, CancellationToken ct)
    {
        var membership = await db.VinculosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId &&
                x.UsuarioId == actor && x.Estado == EstadoVinculo.Ativo && x.Papel == PapelVinculo.Profissional)
            .Select(x => new { x.Id, x.AcceptedInvitationId }).SingleOrDefaultAsync(ct)
            ?? throw BusinessException.NotFound();
        if (membership.AcceptedInvitationId is not Guid headId) throw BusinessException.NotFound();
        var invitations = await db.CompanyInvitations.AsNoTracking().Where(x =>
                x.CompanyId == companyId && x.InviteeId == actor)
            .Select(x => new Invitation(x.Id,
                x.Role == PapelVinculo.Profissional ? PapelVinculo.Profissional : PapelVinculo.Atendente,
                x.Status == InvitationStatus.Pending ? InvitationStatus.Pending :
                    x.Status == InvitationStatus.Accepted ? InvitationStatus.Accepted :
                    x.Status == InvitationStatus.Declined ? InvitationStatus.Declined :
                    x.Status == InvitationStatus.Revoked ? InvitationStatus.Revoked :
                    x.Status == InvitationStatus.Superseded ? InvitationStatus.Superseded : (InvitationStatus)(-1),
                x.CreatedAtUtc, x.ExpiresAtUtc,
                x.ResolvedAtUtc, x.ReplacesInvitationId)).ToListAsync(ct);
        var byId = invitations.ToDictionary(x => x.Id);
        var accepted = new HashSet<Guid>();
        var id = headId;
        Invitation root;
        while (true)
        {
            if (!accepted.Add(id) || !byId.TryGetValue(id, out var invitation))
                throw Inconsistent();
            ValidateInvitation(invitation, now);
            if (id == headId ? invitation.Status != InvitationStatus.Accepted :
                invitation.Status != InvitationStatus.Superseded) throw Inconsistent();
            if (invitation.ReplacesInvitationId is not Guid previousId)
            {
                root = invitation;
                break;
            }
            if (!byId.TryGetValue(previousId, out var previous) || previous.ResolvedAtUtc is null ||
                invitation.CreatedAtUtc < previous.ResolvedAtUtc ||
                invitation.ResolvedAtUtc < previous.ResolvedAtUtc) throw Inconsistent();
            id = previousId;
        }
        var related = new Dictionary<Guid, Invitation> { [root.Id] = root };
        var remaining = invitations.Where(x => x.Id != root.Id).ToList();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var invitation in remaining.ToArray())
            {
                if (invitation.ReplacesInvitationId is not Guid previousId ||
                    !related.TryGetValue(previousId, out var previous)) continue;
                ValidateInvitation(invitation, now);
                if (!accepted.Contains(previousId) || invitation.CreatedAtUtc < previous.ResolvedAtUtc ||
                    invitation.Status is InvitationStatus.Accepted or InvitationStatus.Superseded &&
                    !accepted.Contains(invitation.Id)) throw Inconsistent();
                related.Add(invitation.Id, invitation);
                remaining.Remove(invitation);
                changed = true;
            }
        }
        if (accepted.Any(x => !related.ContainsKey(x))) throw Inconsistent();
        var relatedIds = related.Keys.ToArray();
        if (await db.CompanyInvitations.AsNoTracking().AnyAsync(x => x.ReplacesInvitationId != null &&
                relatedIds.Contains(x.ReplacesInvitationId.Value) &&
                (x.CompanyId != companyId || x.InviteeId != actor || x.Role != PapelVinculo.Profissional), ct))
            throw Inconsistent();
        return new(membership.Id, root, relatedIds);
    }

    private static void ValidateInvitation(Invitation invitation, DateTime now)
    {
        if (invitation.Role != PapelVinculo.Profissional ||
            invitation.Status is not (InvitationStatus.Pending or InvitationStatus.Accepted or
                InvitationStatus.Declined or InvitationStatus.Revoked or InvitationStatus.Superseded) ||
            invitation.CreatedAtUtc > now ||
            invitation.CreatedAtUtc >= invitation.ExpiresAtUtc ||
            invitation.Status == InvitationStatus.Pending && invitation.ResolvedAtUtc != null ||
            invitation.Status != InvitationStatus.Pending && (invitation.ResolvedAtUtc is null ||
                invitation.ResolvedAtUtc < invitation.CreatedAtUtc || invitation.ResolvedAtUtc > now) ||
            invitation.Status is InvitationStatus.Accepted or InvitationStatus.Superseded or InvitationStatus.Declined &&
                invitation.ResolvedAtUtc >= invitation.ExpiresAtUtc) throw Inconsistent();
    }

    private static IQueryable<ScopedEvent> Events(AppDbContext db, Guid actor, Guid companyId,
        Agreement agreement, DateTime queriedAt)
    {
        var rootId = agreement.Root.Id;
        var membershipId = agreement.MembershipId;
        var acceptedAt = agreement.Root.ResolvedAtUtc!.Value;
        var invitationIds = agreement.InvitationIds;
        var invitationEvents = from entry in db.AuditEvents.AsNoTracking()
                               join invitation in db.CompanyInvitations.AsNoTracking()
                                   on entry.ResourceId equals (Guid?)invitation.Id
                               where InvitationActions.Contains(entry.Action) && invitationIds.Contains(invitation.Id)
                               select new ScopedEvent
                               {
                                   Id = entry.Id,
                                   Action = entry.Action,
                                   ResourceId = invitation.Id,
                                   OccurredAt = entry.OccurredAt,
                                   Kind = invitation.ReplacesInvitationId == null ? "convite" : "acordo",
                                   AuthorCategory = entry.ActorId == actor ? "titular" : entry.ActorId != null ? "outra pessoa" :
                                       entry.Action == "AcordoEmpresa.AlteracaoInvalidadaPelaSaida" ? "sistema" : "não registrado",
                                   Inconsistent = entry.EmpresaId != companyId || entry.OccurredAt < invitation.CreatedAtUtc ||
                                       entry.OccurredAt > queriedAt ||
                                       (entry.Action == "ConviteEmpresa.Criado" || entry.Action == "ConviteEmpresa.LinkRenovado" ||
                                        entry.Action == "ConviteEmpresa.Accepted" || entry.Action == "ConviteEmpresa.Declined" ||
                                        entry.Action == "ConviteEmpresa.Revoked") && invitation.ReplacesInvitationId != null ||
                                       (entry.Action == "AcordoEmpresa.AlteracaoProposta" || entry.Action == "AcordoEmpresa.AlteracaoAceita" ||
                                        entry.Action == "AcordoEmpresa.AlteracaoRecusada" || entry.Action == "AcordoEmpresa.AlteracaoRevogada" ||
                                        entry.Action == "AcordoEmpresa.AlteracaoInvalidadaPelaSaida") && invitation.ReplacesInvitationId == null ||
                                       (entry.Action == "ConviteEmpresa.Criado" || entry.Action == "AcordoEmpresa.AlteracaoProposta") &&
                                           entry.OccurredAt != invitation.CreatedAtUtc ||
                                       (entry.Action == "ConviteEmpresa.Accepted" || entry.Action == "AcordoEmpresa.AlteracaoAceita") &&
                                           (invitation.Status != InvitationStatus.Accepted && invitation.Status != InvitationStatus.Superseded ||
                                            entry.OccurredAt != invitation.ResolvedAtUtc) ||
                                       (entry.Action == "ConviteEmpresa.Declined" || entry.Action == "AcordoEmpresa.AlteracaoRecusada") &&
                                           (invitation.Status != InvitationStatus.Declined || entry.OccurredAt != invitation.ResolvedAtUtc) ||
                                       (entry.Action == "ConviteEmpresa.Revoked" || entry.Action == "AcordoEmpresa.AlteracaoRevogada" ||
                                        entry.Action == "AcordoEmpresa.AlteracaoInvalidadaPelaSaida") &&
                                           (invitation.Status != InvitationStatus.Revoked || entry.OccurredAt != invitation.ResolvedAtUtc) ||
                                       entry.Action == "ConviteEmpresa.LinkRenovado" &&
                                           (entry.OccurredAt >= invitation.ExpiresAtUtc || invitation.ResolvedAtUtc != null &&
                                               entry.OccurredAt > invitation.ResolvedAtUtc)
                               };
        var bookingEvents = from entry in db.AuditEvents.AsNoTracking()
                            join snapshot in db.Set<BookingFinancialSnapshot>().AsNoTracking()
                                on entry.ResourceId equals (Guid?)snapshot.BookingId
                            join booking in db.ContextBookings.AsNoTracking() on snapshot.BookingId equals booking.Id
                            where entry.Action == "AgendamentoEmpresa.Criado" && snapshot.AgreementInvitationId != null &&
                                (snapshot.AgreementInvitationId == rootId || snapshot.OriginalProfessionalId == actor &&
                                    (snapshot.CompanyId == companyId || booking.CompanyId == companyId || entry.EmpresaId == companyId)) &&
                                (snapshot.AgreementInvitationId == rootId || !db.CompanyInvitations.Any(x =>
                                    x.Id == snapshot.AgreementInvitationId && x.CompanyId == companyId && x.InviteeId == actor &&
                                    x.Role == PapelVinculo.Profissional && x.ReplacesInvitationId == null &&
                                    (x.Status == InvitationStatus.Accepted || x.Status == InvitationStatus.Superseded)))
                            select new ScopedEvent
                            {
                                Id = entry.Id,
                                Action = entry.Action,
                                ResourceId = booking.Id,
                                OccurredAt = entry.OccurredAt,
                                Kind = "atendimento",
                                AuthorCategory = entry.ActorId == actor ? "titular" : entry.ActorId != null ? "outra pessoa" : "não registrado",
                                Inconsistent = entry.EmpresaId != companyId || snapshot.CompanyId != companyId ||
                                    snapshot.PersonalOwnerId != null || snapshot.OriginalProfessionalId != actor ||
                                    snapshot.MembershipId != membershipId || snapshot.AgreementInvitationId != rootId ||
                                    booking.CompanyId != companyId || booking.PersonalOwnerId != null ||
                                    booking.Customer.CompanyId != companyId || booking.Customer.PersonalOwnerId != null ||
                                    booking.Service.CompanyId != companyId || booking.Service.PersonalOwnerId != null ||
                                    booking.SpaceId == null || booking.Space!.EmpresaId != companyId ||
                                    snapshot.CapturedAtUtc != booking.CreatedAtUtc || snapshot.CapturedAtUtc < acceptedAt ||
                                    entry.OccurredAt < snapshot.CapturedAtUtc || entry.OccurredAt > queriedAt
                            };
        return invitationEvents.Concat(bookingEvents);
    }

    private static (DateTime OccurredAt, Guid Id) DecodeCursor(string cursor, Guid actor, Guid companyId, Guid rootId)
    {
        if (cursor.Length is < 1 or > 512 || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != 7 || parts[0] != "1" || parts[1] != Scope ||
            !Guid.TryParseExact(parts[2], "N", out var person) || person != actor ||
            !Guid.TryParseExact(parts[3], "N", out var company) || company != companyId ||
            !Guid.TryParseExact(parts[4], "N", out var root) || root != rootId ||
            !long.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks ||
            !Guid.TryParseExact(parts[6], "N", out var id) || id == Guid.Empty) throw BusinessException.Invalid();
        return (new DateTime(ticks, DateTimeKind.Utc), id);
    }

    private static BusinessException Inconsistent() => new(409, "AUDITORIA_DADOS_INCONSISTENTES",
        "Não foi possível verificar os registros profissionais deste acordo.");

    private sealed record Invitation(Guid Id, PapelVinculo Role, InvitationStatus Status, DateTime CreatedAtUtc,
        DateTime ExpiresAtUtc, DateTime? ResolvedAtUtc, Guid? ReplacesInvitationId);
    private sealed record Agreement(Guid MembershipId, Invitation Root, Guid[] InvitationIds);
    private sealed class ScopedEvent
    {
        public Guid Id { get; init; }
        public required string Action { get; init; }
        public Guid ResourceId { get; init; }
        public DateTime OccurredAt { get; init; }
        public required string Kind { get; init; }
        public required string AuthorCategory { get; init; }
        public bool Inconsistent { get; init; }
    }
}
