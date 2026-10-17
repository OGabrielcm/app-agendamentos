using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Finance;

public sealed record BookingFinancialSnapshotDto(Guid BookingId, string State,
    DateOnly? OriginalServiceDate, long? PriceCents, string Currency, Guid? CompanyId,
    Guid? PersonalOwnerId, Guid? OriginalProfessionalId, Guid? AgreementInvitationId,
    Guid? FinancialTermsVersionId, int? FinancialTermsVersionNumber,
    DateOnly? FinancialTermsEffectiveFrom, bool? RequiresAbsenceApproval,
    FinancialMonetaryTermsDto? MonetaryTerms, DateTime? CapturedAtUtc, bool AttributionNeedsReview);

internal sealed record BookingFinancialEvidence(BookingFinancialSnapshot? Snapshot, bool AttributionNeedsReview);

public sealed class BookingFinancialSnapshotService(AppDbContext db, FinancialTermsService terms,
    IDbContextFactory<AppDbContext> factory, TimeProvider clock)
{
    internal async Task CaptureAsync(Guid actor, ContextBooking booking,
        VinculoEmpresa? membership, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A captura financeira exige a transação de criação do atendimento.");
        Guid? agreementId = null;
        FinancialTermsVersion? version = null;
        if (booking.CompanyId is Guid companyId)
        {
            if (membership is null || membership.EmpresaId != companyId || membership.UsuarioId != booking.ProfessionalId)
                throw new InvalidOperationException("O vínculo da captura financeira não corresponde ao atendimento.");
            (agreementId, version) = await terms.ResolveForBookingAsync(membership, booking.Date, ct);
        }
        var snapshot = new BookingFinancialSnapshot
        {
            BookingId = booking.Id,
            Booking = booking,
            State = booking.PersonalOwnerId is not null ? BookingFinancialState.Personal :
                version?.Currency is not null ? BookingFinancialState.Known : BookingFinancialState.Unknown,
            OriginalServiceDate = booking.Date,
            PriceCents = checked((long)(booking.Price * 100m)),
            PersonalOwnerId = booking.PersonalOwnerId,
            CompanyId = booking.CompanyId,
            OriginalProfessionalId = booking.ProfessionalId,
            MembershipId = membership?.Id,
            AgreementInvitationId = agreementId,
            FinancialTermsVersionId = version?.Id,
            FinancialTermsVersionNumber = version?.VersionNumber,
            FinancialTermsEffectiveFrom = version?.EffectiveFrom,
            RequiresAbsenceApproval = version?.RequiresAbsenceApproval,
            Currency = version?.Currency,
            RentCents = version?.RentCents,
            RentPeriod = version?.RentPeriod,
            CommissionPercent = version?.CommissionPercent,
            CommissionBasis = version?.CommissionBasis,
            SettlementPeriod = version?.SettlementPeriod,
            CapturedById = actor,
            CapturedAtUtc = booking.CreatedAtUtc
        };
        db.Set<BookingFinancialSnapshot>().Add(snapshot);
    }

    internal static async Task<BookingFinancialEvidence> ReadVerifiedEvidenceAsync(AppDbContext context,
        ContextBooking booking, CancellationToken ct)
    {
        var snapshot = await context.Set<BookingFinancialSnapshot>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.BookingId == booking.Id, ct);
        if (snapshot is not null) await EnsureConsistentAsync(context, snapshot, booking, ct);
        var accepted = await context.BookingChangeProposals.AsNoTracking().Where(x =>
            x.BookingId == booking.Id && x.Status == BookingProposalStatus.Accepted)
            .OrderBy(x => x.DecidedAtUtc).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        if (snapshot is not null) EnsureProvenance(snapshot, booking, accepted);
        return new(snapshot, accepted.Any(x => x.OriginalProfessionalId != x.ProfessionalId) ||
            snapshot is not null && booking.ProfessionalId != snapshot.OriginalProfessionalId);
    }

    public async Task<BookingFinancialSnapshotDto> GetAsync(PersonalExportCredential credential, Guid bookingId, CancellationToken ct)
    {
        BookingFinancialSnapshot? snapshot;
        Guid? companyId;
        Guid? personalOwnerId;
        Guid currentProfessionalId;
        bool transferred;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var booking = await db.ContextBookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == bookingId, ct)
                ?? throw BusinessException.NotFound();
            companyId = booking.CompanyId;
            personalOwnerId = booking.PersonalOwnerId;
            currentProfessionalId = booking.ProfessionalId;
            var evidence = await ReadVerifiedEvidenceAsync(db, booking, ct);
            snapshot = evidence.Snapshot;
            transferred = evidence.AttributionNeedsReview;
            await transaction.CommitAsync(ct);
        }
        await using var check = await factory.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        if (snapshot is null)
        {
            var current = await check.ContextBookings.AsNoTracking().Where(x => x.Id == bookingId)
                .Select(x => new { x.CompanyId, x.PersonalOwnerId, x.ProfessionalId })
                .SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
            companyId = current.CompanyId;
            personalOwnerId = current.PersonalOwnerId;
            currentProfessionalId = current.ProfessionalId;
        }
        await EnsureAuthorizedAsync(check, credential.Actor, personalOwnerId, companyId,
            snapshot?.OriginalProfessionalId ?? currentProfessionalId, ct);
        if (snapshot is null)
            return new(bookingId, "LegacyUnknown", null, null, "BRL", companyId, personalOwnerId,
                null, null, null, null, null, null, null, null, transferred);
        return new(snapshot.BookingId, snapshot.State.ToString(), snapshot.OriginalServiceDate,
            snapshot.PriceCents, "BRL", snapshot.CompanyId, snapshot.PersonalOwnerId,
            snapshot.OriginalProfessionalId, snapshot.AgreementInvitationId,
            snapshot.FinancialTermsVersionId, snapshot.FinancialTermsVersionNumber,
            snapshot.FinancialTermsEffectiveFrom, snapshot.RequiresAbsenceApproval,
            FinancialMonetaryTerms.Map(snapshot.Currency, snapshot.RentCents, snapshot.RentPeriod,
                snapshot.CommissionPercent, snapshot.CommissionBasis, snapshot.SettlementPeriod),
            snapshot.CapturedAtUtc, transferred || currentProfessionalId != snapshot.OriginalProfessionalId);
    }

    private static async Task EnsureConsistentAsync(AppDbContext context, BookingFinancialSnapshot snapshot,
        ContextBooking booking, CancellationToken ct)
    {
        var companyId = booking.CompanyId;
        var personalOwnerId = booking.PersonalOwnerId;
        if (snapshot.CompanyId != companyId || snapshot.PersonalOwnerId != personalOwnerId ||
            snapshot.PriceCents != booking.Price * 100m)
            throw Inconsistent();
        if (companyId is null)
        {
            if (snapshot.State != BookingFinancialState.Personal || snapshot.OriginalProfessionalId != personalOwnerId)
                throw Inconsistent();
            return;
        }
        if (!await context.VinculosEmpresa.AsNoTracking().AnyAsync(x => x.Id == snapshot.MembershipId &&
            x.EmpresaId == companyId && x.UsuarioId == snapshot.OriginalProfessionalId, ct))
            throw Inconsistent();
        if (snapshot.AgreementInvitationId is Guid agreementId && !await context.CompanyInvitations.AsNoTracking()
            .AnyAsync(x => x.Id == agreementId && x.CompanyId == companyId &&
                x.InviteeId == snapshot.OriginalProfessionalId && x.Role == PapelVinculo.Profissional &&
                x.ReplacesInvitationId == null && (x.Status == InvitationStatus.Accepted ||
                    x.Status == InvitationStatus.Superseded), ct)) throw Inconsistent();
        if (snapshot.FinancialTermsVersionId is not Guid versionId) return;
        var version = await context.Set<FinancialTermsVersion>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == versionId, ct);
        if (version is null || version.Status != FinancialTermsStatus.Accepted ||
            version.MembershipId != snapshot.MembershipId || version.AgreementInvitationId != snapshot.AgreementInvitationId ||
            version.VersionNumber != snapshot.FinancialTermsVersionNumber || version.EffectiveFrom != snapshot.FinancialTermsEffectiveFrom ||
            version.EffectiveFrom > snapshot.OriginalServiceDate || version.RequiresAbsenceApproval != snapshot.RequiresAbsenceApproval ||
            version.Currency != snapshot.Currency || version.RentCents != snapshot.RentCents || version.RentPeriod != snapshot.RentPeriod ||
            version.CommissionPercent != snapshot.CommissionPercent || version.CommissionBasis != snapshot.CommissionBasis ||
            version.SettlementPeriod != snapshot.SettlementPeriod) throw Inconsistent();
    }

    private static void EnsureProvenance(BookingFinancialSnapshot snapshot, ContextBooking booking,
        IReadOnlyList<BookingChangeProposal> accepted)
    {
        if (accepted.Count == 0)
        {
            if (snapshot.OriginalProfessionalId != booking.ProfessionalId || snapshot.OriginalServiceDate != booking.Date)
                throw Inconsistent();
            return;
        }
        if (accepted.Any(x => x.DecidedAtUtc is null || x.CompanyId != booking.CompanyId ||
            x.PersonalOwnerId != booking.PersonalOwnerId || x.CustomerId != booking.CustomerId)) throw Inconsistent();
        var remaining = accepted.ToList();
        var current = (booking.ProfessionalId, booking.SpaceId, booking.Date, booking.StartsAtUtc, booking.EndsAtUtc);
        while (remaining.Count > 0)
        {
            var latest = remaining.Max(x => x.DecidedAtUtc);
            var candidates = remaining.Where(x => x.DecidedAtUtc == latest &&
                (x.ProfessionalId, x.SpaceId, x.Date, x.StartsAtUtc, x.EndsAtUtc) == current).Take(2).ToArray();
            if (candidates.Length != 1) throw Inconsistent();
            var previous = candidates[0];
            current = (previous.OriginalProfessionalId, previous.OriginalSpaceId, previous.OriginalDate,
                previous.OriginalStartsAtUtc, previous.OriginalEndsAtUtc);
            remaining.Remove(previous);
        }
        if (current.ProfessionalId != snapshot.OriginalProfessionalId || current.Date != snapshot.OriginalServiceDate)
            throw Inconsistent();
    }

    private static async Task EnsureAuthorizedAsync(AppDbContext check, Guid actor, Guid? personalOwnerId, Guid? companyId,
        Guid originalProfessionalId, CancellationToken ct)
    {
        if (personalOwnerId is not null)
        {
            if (personalOwnerId != actor) throw BusinessException.NotFound();
            return;
        }
        if (actor == originalProfessionalId) return;
        if (companyId is not Guid id || !await check.Empresas.AsNoTracking().AnyAsync(x =>
            x.Id == id && (x.ProprietarioId == actor || check.PermissoesVinculo.Any(p =>
                p.Vinculo.EmpresaId == id && p.Vinculo.UsuarioId == actor && p.Vinculo.Estado == EstadoVinculo.Ativo &&
                p.Funcao == FuncoesEmpresa.FinanceiroDashboardLer && p.Permitida)), ct)) throw BusinessException.NotFound();
    }

    private static BusinessException Inconsistent() => new(409, "FINANCIAL_SNAPSHOT_INCONSISTENT",
        "A origem da captura financeira não pôde ser verificada.");
}
