using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed record SeriesProposalChoice(Guid BookingId, string? Action,
    DateOnly? Date = null, TimeOnly? StartTime = null);
public sealed record SeriesProposalInput(IReadOnlyList<SeriesProposalChoice>? Occurrences);
public sealed record SeriesProposalCreateInput(IReadOnlyList<SeriesProposalChoice>? Occurrences,
    string? Fingerprint);
public sealed record SeriesProposalOccurrence(SeriesCancellationOccurrence Original, string Action,
    DateOnly? ProposedDate, TimeOnly? ProposedStartTime, TimeOnly? ProposedEndTime,
    DateTime? ExpiresAtUtc, string? ProblemCode, string? Problem);
public sealed record SeriesProposalPreview(Guid AnchorId, Guid SeriesId, string TimeZoneId,
    string Fingerprint, IReadOnlyList<SeriesProposalOccurrence> Occurrences, bool CanCreate);
public sealed record SeriesProposalResult(IReadOnlyList<BookingChangeProposalDto> Proposals,
    IReadOnlyList<Guid> KeptIds);

public sealed class SeriesProposalService(AppDbContext db, SeriesCancellationService series,
    BookingChangeProposalService proposals, TimeProvider clock)
{
    private sealed record Evaluation(SeriesProposalPreview Preview,
        IReadOnlyDictionary<Guid, BookingChangeProposalService.PreparedProposal> Prepared);

    public Task<SeriesCancellationPreview> OccurrencesAsync(Guid actor, Guid? companyId,
        Guid anchorId, CancellationToken ct) => series.PreviewAsync(actor, companyId, anchorId, ct);

    public async Task<SeriesProposalPreview> PreviewAsync(Guid actor, Guid? companyId,
        Guid anchorId, SeriesProposalInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var evaluation = await EvaluateAsync(actor, companyId, anchorId, input.Occurrences, ct);
        await transaction.CommitAsync(ct);
        return evaluation.Preview;
    }

    public async Task<SeriesProposalResult> CreateAsync(Guid actor, Guid? companyId,
        Guid anchorId, SeriesProposalCreateInput input, CancellationToken ct)
    {
        if (input.Fingerprint is not { Length: 64 } fingerprint || !fingerprint.All(Uri.IsHexDigit))
            throw BusinessException.Invalid();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var evaluation = await EvaluateAsync(actor, companyId, anchorId, input.Occurrences, ct, true);
            if (!string.Equals(fingerprint, evaluation.Preview.Fingerprint, StringComparison.Ordinal) ||
                !evaluation.Preview.CanCreate) throw Changed();
            var created = new List<BookingChangeProposalDto>();
            foreach (var row in evaluation.Preview.Occurrences.Where(x => x.Action == "propose"))
                created.Add(await proposals.CreateValidatedAsync(actor, companyId,
                    evaluation.Prepared[row.Original.Id], ct));
            var now = clock.GetUtcNow().UtcDateTime;
            if (evaluation.Preview.Occurrences.Any(x => x.Original.StartsAtUtc <= now) ||
                evaluation.Prepared.Values.Any(x => x.StartsAtUtc <= now || x.ExpiresAtUtc <= now)) throw Changed();
            await transaction.CommitAsync(ct);
            return new(created, evaluation.Preview.Occurrences.Where(x => x.Action == "keep")
                .Select(x => x.Original.Id).ToArray());
        }
        catch (Exception error) when (ContextBookingService.DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    private async Task<Evaluation> EvaluateAsync(Guid actor, Guid? companyId, Guid anchorId,
        IReadOnlyList<SeriesProposalChoice>? input, CancellationToken ct, bool confirming = false)
    {
        var snapshot = await series.ReadAsync(actor, companyId, anchorId, ct);
        if (input is not { Count: >= 1 and <= 120 } ||
            input.Any(x => x is null || x.BookingId == Guid.Empty || x.Action is not ("keep" or "propose") ||
                x.Action == "keep" && (x.Date is not null || x.StartTime is not null)) ||
            input.Select(x => x.BookingId).Distinct().Count() != input.Count ||
            !input.Any(x => x.Action == "propose")) throw BusinessException.Invalid();
        var choices = input.ToDictionary(x => x.BookingId);
        if (input.Count != snapshot.Occurrences.Count || snapshot.Occurrences.Any(x => !choices.ContainsKey(x.Id)))
            throw confirming ? Changed() : BusinessException.Invalid();
        var results = new List<SeriesProposalOccurrence>();
        var prepared = new Dictionary<Guid, BookingChangeProposalService.PreparedProposal>();
        foreach (var original in snapshot.Occurrences)
        {
            var choice = choices[original.Id];
            if (choice.Action == "keep")
            {
                results.Add(new(original, "keep", null, null, null, null, null, null));
                continue;
            }
            try
            {
                if (choice.Date is not DateOnly date || choice.StartTime is not TimeOnly start)
                    throw BusinessException.Invalid();
                var candidate = await proposals.ValidateCreationAsync(actor, companyId, original.Id,
                    date, start, null, null, ct);
                prepared.Add(original.Id, candidate);
                results.Add(new(original, "propose", date, start, candidate.EndTime,
                    candidate.ExpiresAtUtc, null, null));
            }
            catch (BusinessException error) when (error.Status is 400 or 409)
            {
                results.Add(new(original, "propose", null, null, null, null, error.Code, error.Message));
            }
        }
        for (var index = 0; index < results.Count; index++)
        {
            if (!prepared.TryGetValue(results[index].Original.Id, out var candidate)) continue;
            if (prepared.Values.Any(other => other.Booking.Id != candidate.Booking.Id &&
                other.StartsAtUtc < candidate.EndsAtUtc && other.EndsAtUtc > candidate.StartsAtUtc &&
                (other.ProfessionalId == candidate.ProfessionalId || companyId is not null &&
                    (other.SpaceId == candidate.SpaceId || other.Booking.IdentityCustomerId == candidate.Booking.IdentityCustomerId))))
                results[index] = results[index] with
                {
                    ProposedDate = null,
                    ProposedStartTime = null,
                    ProposedEndTime = null,
                    ExpiresAtUtc = null,
                    ProblemCode = "PROPOSTAS_CONFLITANTES",
                    Problem = "As alternativas escolhidas se sobrepõem. Ajuste os horários antes de confirmar."
                };
        }
        var fingerprint = await FingerprintAsync(actor, companyId, snapshot,
            snapshot.Occurrences.Select(x => choices[x.Id]).ToArray(), results, ct);
        return new(new(snapshot.AnchorId, snapshot.SeriesId, snapshot.TimeZoneId,
            fingerprint, results, results.All(x => x.ProblemCode is null)), prepared);
    }

    private async Task<string> FingerprintAsync(Guid actor, Guid? companyId,
        SeriesCancellationPreview snapshot, IReadOnlyList<SeriesProposalChoice> choices,
        IReadOnlyList<SeriesProposalOccurrence> results, CancellationToken ct)
    {
        var professionalIds = snapshot.Occurrences.Select(x => x.ProfessionalId).Distinct().ToArray();
        var spaceIds = snapshot.Occurrences.Where(x => x.SpaceId is not null).Select(x => x.SpaceId!.Value)
            .Distinct().ToArray();
        var ids = snapshot.Occurrences.Select(x => x.Id).ToArray();
        var dates = snapshot.Occurrences.Select(x => x.Date).Concat(choices.Where(x => x.Date is not null)
            .Select(x => x.Date!.Value)).ToArray();
        var months = dates.Select(x => x.Year * 12 + x.Month).Distinct().ToArray();
        var originals = await db.ContextBookings.AsNoTracking().Where(x => ids.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.CustomerId, x.IdentityCustomerId, x.ServiceId }).ToListAsync(ct);
        var customerIds = originals.Select(x => x.IdentityCustomerId).Distinct().ToArray();
        var serviceIds = originals.Select(x => x.ServiceId).Distinct().ToArray();
        var bookings = await db.ContextBookings.AsNoTracking().Where(x => months.Contains(x.Date.Year * 12 + x.Date.Month) &&
                (professionalIds.Contains(x.ProfessionalId) || companyId != null && x.CompanyId == companyId &&
                    (customerIds.Contains(x.IdentityCustomerId) || x.SpaceId != null && spaceIds.Contains(x.SpaceId.Value))))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.PersonalOwnerId,
                x.CompanyId,
                x.CustomerId,
                x.IdentityCustomerId,
                x.ServiceId,
                x.ProfessionalId,
                x.SpaceId,
                x.ServiceName,
                x.DurationMinutes,
                x.Price,
                x.Date,
                x.StartTime,
                x.EndTime,
                x.StartsAtUtc,
                x.EndsAtUtc,
                x.Status,
                x.AllowCustomerOverlap,
                x.SeriesId,
                x.SeriesIndex
            }).ToListAsync(ct);
        var holds = await db.BookingChangeProposals.AsNoTracking().Where(x =>
                ids.Contains(x.BookingId) || months.Contains(x.Date.Year * 12 + x.Date.Month) &&
                (professionalIds.Contains(x.ProfessionalId) || companyId != null && x.CompanyId == companyId &&
                    (customerIds.Contains(x.IdentityCustomerId) || x.SpaceId != null && spaceIds.Contains(x.SpaceId.Value))))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.BookingId,
                x.Status,
                x.ProfessionalId,
                x.SpaceId,
                x.CustomerId,
                x.IdentityCustomerId,
                x.StartsAtUtc,
                x.EndsAtUtc,
                x.ExpiresAtUtc
            }).ToListAsync(ct);
        var services = await db.ContextServices.AsNoTracking().Where(x => serviceIds.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.PersonalOwnerId,
                x.CompanyId,
                x.ProfessionalOwnerId,
                x.Name,
                x.DurationMinutes,
                x.Price,
                x.Active
            }).ToListAsync(ct);
        var customers = await db.ContextCustomers.AsNoTracking().Where(x => customerIds.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.PersonalOwnerId,
                x.CompanyId,
                x.Name,
                x.Email,
                x.Mobile,
                x.Active
            }).ToListAsync(ct);
        var accounts = await db.Users.AsNoTracking().Where(x => x.Id == actor || professionalIds.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.AccessEnabled, x.PendingInvitation }).ToListAsync(ct);
        var companies = await db.Empresas.AsNoTracking().Where(x => x.Id == companyId)
            .Select(x => new { x.Id, x.ProprietarioId, x.AssinaturaAtiva, x.PilotoAtivo, x.ModoCatalogo, x.AllowCustomerOverlap })
            .ToListAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var paidCycles = await db.Set<SubscriptionPaidCycle>().AsNoTracking().Where(x =>
                companyId != null && x.CompanyId == companyId || x.PersonalOwnerId == actor ||
                x.PersonalOwnerId != null && professionalIds.Contains(x.PersonalOwnerId.Value))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.PersonalOwnerId,
                x.CompanyId,
                x.SpaceLimit,
                x.StartsAtUtc,
                x.EndsAtUtc,
                active = x.StartsAtUtc <= now && x.EndsAtUtc > now
            }).ToListAsync(ct);
        var spaces = await db.EspacosEmpresa.AsNoTracking().Where(x => spaceIds.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.EmpresaId, x.Ativo }).ToListAsync(ct);
        var memberships = await db.VinculosEmpresa.AsNoTracking().Where(x =>
                professionalIds.Contains(x.UsuarioId) || x.UsuarioId == actor && x.EmpresaId == companyId)
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.EmpresaId,
                x.UsuarioId,
                x.Estado,
                x.Papel,
                x.AcceptedInvitationId
            }).ToListAsync(ct);
        var membershipIds = memberships.Select(x => x.Id).ToArray();
        var permissions = await db.PermissoesVinculo.AsNoTracking().Where(x => membershipIds.Contains(x.VinculoId))
            .OrderBy(x => x.VinculoId).ThenBy(x => x.Funcao)
            .Select(x => new { x.VinculoId, x.Funcao, x.Permitida }).ToListAsync(ct);
        var periods = await db.ContractedPeriods.AsNoTracking().Where(x =>
                professionalIds.Contains(x.Invitation.InviteeId))
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.InvitationId,
                x.Invitation.Status,
                x.SpaceId,
                x.DayOfWeek,
                x.StartsAt,
                x.EndsAt
            }).ToListAsync(ct);
        var exits = await db.MembershipExitRequests.AsNoTracking().Where(x => membershipIds.Contains(x.MembershipId))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.MembershipId, x.Status, x.DesiredExitDate }).ToListAsync(ct);
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            actor,
            companyId,
            snapshot.Fingerprint,
            choices,
            outcomes = results.Select(x => new { x.Original.Id, x.Action, x.ProblemCode }),
            bookings,
            holds,
            services,
            customers,
            accounts,
            companies,
            paidCycles,
            spaces,
            memberships,
            permissions,
            periods,
            exits
        })));
    }

    private static BusinessException Changed() => new(409, "SERIE_PROPOSTA_REVISAR",
        "A série, a disponibilidade ou as escolhas mudaram. Atualize a prévia antes de confirmar.");
}
