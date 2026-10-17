using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed record CustomerMergeFieldSources(Guid? NameSourceCustomerId, Guid? EmailSourceCustomerId,
    Guid? MobileSourceCustomerId, Guid? ActiveSourceCustomerId);
public sealed record CustomerMergePreviewInput(string? ReviewFingerprint, Guid SurvivorCustomerId,
    CustomerMergeFieldSources? Fields);
public sealed record CustomerMergeConfirmationInput(string? ReviewFingerprint, string? PreviewDigest,
    Guid SurvivorCustomerId, CustomerMergeFieldSources? Fields);
public sealed record CustomerMergeAssociations(Guid CustomerId, int Bookings, int Proposals, int Links,
    int Notifications, int FailedNotifications, int InboxEntries, int Reviews);
public sealed record CustomerMergeConflict(string Code, int Count, string Message);
public sealed record CustomerMergePreview(string ContractVersion, Guid ReviewId, Guid SurvivorCustomerId,
    Guid SourceCustomerId, ContextCustomerDto Result, IReadOnlyList<string> DifferingFields,
    IReadOnlyList<CustomerMergeAssociations> Associations, IReadOnlyList<CustomerMergeConflict> Conflicts,
    string ReviewFingerprint, string PreviewDigest);

internal sealed record CustomerMergeSnapshot(
    object[] Bookings,
    object[] Proposals,
    object[] ExceptionProposals,
    object[] ExceptionDecisions,
    object[] Notifications,
    object[] InboxEntries,
    object[] Reviews,
    object[] IdentityMembers,
    IReadOnlyList<CustomerMergeAssociations> Associations,
    IReadOnlyList<CustomerMergeConflict> Conflicts);

public sealed partial class CustomerDuplicateReviewService
{
    public async Task<CustomerMergePreview> MergePreviewAsync(Guid actor, Guid? companyId, Guid id,
        CustomerMergePreviewInput input, CancellationToken ct)
    {
        ValidateMergeInput(input.ReviewFingerprint, input.SurvivorCustomerId, input.Fields);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await EnsureManagerAsync(actor, companyId, ct);
        var review = await LoadReviewAsync(actor, companyId, id, ct);
        var result = await BuildMergePreviewAsync(actor, companyId, review, input.ReviewFingerprint!,
            input.SurvivorCustomerId, input.Fields!, ct);
        await transaction.CommitAsync(ct);
        await EnsureManagerAsync(actor, companyId, ct);
        return result;
    }

    private async Task<CustomerMergePreview> BuildMergePreviewAsync(Guid actor, Guid? companyId,
        CustomerDuplicateReview review, string reviewFingerprint, Guid survivorCustomerId,
        CustomerMergeFieldSources fields, CancellationToken ct)
    {
        ValidateReferences(review, actor, companyId);
        if (review.Status != CustomerDuplicateReviewStatus.Pending ||
            !string.Equals(Map(review, actor, companyId).ReviewFingerprint, reviewFingerprint, StringComparison.Ordinal))
            throw new BusinessException(409, "REVISAO_CLIENTES_REVISAR",
                "A revisão ou os dados dos clientes mudaram. Consulte as revisões antes de preparar outra prévia.");
        var ids = new[] { review.FirstCustomerId, review.SecondCustomerId };
        if (!ids.Contains(survivorCustomerId) ||
            !ids.Contains(fields.NameSourceCustomerId!.Value) ||
            !ids.Contains(fields.EmailSourceCustomerId!.Value) ||
            !ids.Contains(fields.MobileSourceCustomerId!.Value) ||
            !ids.Contains(fields.ActiveSourceCustomerId!.Value))
            throw BusinessException.Invalid();
        var owner = companyId is null ? actor : (Guid?)null;
        var bookingsQuery = db.ContextBookings.AsNoTracking().Where(x => ids.Contains(x.CustomerId));
        if (await bookingsQuery.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                x.Service.PersonalOwnerId != owner || x.Service.CompanyId != companyId, ct))
            throw InconsistentAssociations();
        var bookingRows = await bookingsQuery.OrderBy(x => x.Id).Select(x => new
        {
            x.Id,
            x.CustomerId,
            x.IdentityCustomerId,
            x.PersonalOwnerId,
            x.CompanyId,
            x.ServiceId,
            x.Status,
            x.StartsAtUtc,
            x.EndsAtUtc,
            x.AllowCustomerOverlap,
            x.SeriesId,
            x.CustomerLinkHash
        }).ToListAsync(ct);
        var bookingIds = bookingRows.Select(x => x.Id).ToArray();
        var seriesIds = bookingRows.Where(x => x.SeriesId.HasValue).Select(x => x.SeriesId!.Value).Distinct().ToArray();
        var proposalsQuery = db.BookingChangeProposals.AsNoTracking().Where(x => ids.Contains(x.CustomerId) ||
            bookingIds.Contains(x.BookingId));
        if (await proposalsQuery.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                x.Booking.PersonalOwnerId != owner || x.Booking.CompanyId != companyId ||
                x.CustomerId != x.Booking.CustomerId || !ids.Contains(x.CustomerId), ct))
            throw InconsistentAssociations();
        var proposalRows = await proposalsQuery.OrderBy(x => x.Id).Select(x => new
        {
            x.Id,
            x.BookingId,
            x.CustomerId,
            x.IdentityCustomerId,
            x.PersonalOwnerId,
            x.CompanyId,
            x.Status,
            x.StartsAtUtc,
            x.EndsAtUtc,
            x.ExpiresAtUtc
        }).ToListAsync(ct);
        var proposalIds = proposalRows.Select(x => x.Id).ToArray();
        CompanyBookingExceptionProposal[] exceptionRows = [];
        CompanyBookingExceptionDecision[] exceptionDecisions = [];
        if (companyId is Guid exceptionCompany)
        {
            var exceptionsQuery = db.CompanyBookingExceptionProposals.AsNoTracking()
                .Where(x => ids.Contains(x.CustomerId));
            if (await exceptionsQuery.AnyAsync(x => x.CompanyId != exceptionCompany, ct))
                throw InconsistentAssociations();
            exceptionRows = await exceptionsQuery.OrderBy(x => x.Id).ToArrayAsync(ct);
            var exceptionIds = exceptionRows.Select(x => x.Id).ToArray();
            exceptionDecisions = await db.CompanyBookingExceptionDecisions.AsNoTracking()
                .Where(x => exceptionIds.Contains(x.ProposalId)).OrderBy(x => x.ProposalId).ThenBy(x => x.Id)
                .ToArrayAsync(ct);
        }
        var notificationsQuery = db.NotificationJobs.AsNoTracking().Where(x => ids.Contains(x.CustomerId) ||
                x.BookingId != null && bookingIds.Contains(x.BookingId.Value) ||
                x.ProposalId != null && proposalIds.Contains(x.ProposalId.Value) ||
                x.SeriesId != null && seriesIds.Contains(x.SeriesId.Value));
        if (await notificationsQuery.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                !ids.Contains(x.CustomerId) ||
                x.BookingId != null && (x.Booking!.PersonalOwnerId != owner || x.Booking.CompanyId != companyId ||
                    x.Booking.CustomerId != x.CustomerId) ||
                x.ProposalId != null && (x.Proposal!.PersonalOwnerId != owner || x.Proposal.CompanyId != companyId ||
                    x.Proposal.CustomerId != x.CustomerId || x.Proposal.BookingId != x.BookingId) ||
                x.SeriesId != null && (!db.ContextBookings.Any(b => b.SeriesId == x.SeriesId && b.CustomerId == x.CustomerId &&
                    b.PersonalOwnerId == owner && b.CompanyId == companyId) ||
                    db.ContextBookings.Any(b => b.SeriesId == x.SeriesId && (b.CustomerId != x.CustomerId ||
                        b.PersonalOwnerId != owner || b.CompanyId != companyId))), ct))
            throw InconsistentAssociations();
        var notificationRows = await notificationsQuery
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.CustomerId,
                x.PersonalOwnerId,
                x.CompanyId,
                x.BookingId,
                x.ProposalId,
                x.SeriesId,
                x.Status,
                x.Kind,
                x.CapturedAtUtc
            }).ToListAsync(ct);
        var jobIds = notificationRows.Select(x => x.Id).ToArray();
        var inboxRows = await db.LocalInboxEntries.AsNoTracking().Where(x => jobIds.Contains(x.JobId))
            .OrderBy(x => x.JobId).Select(x => new { x.JobId, x.CapturedAtUtc }).ToListAsync(ct);
        var relatedReviewsQuery = db.CustomerDuplicateReviews.AsNoTracking().Where(x =>
            ids.Contains(x.FirstCustomerId) || ids.Contains(x.SecondCustomerId));
        var relatedReviewRows = await relatedReviewsQuery.OrderBy(x => x.Id).Select(x => new
        {
            x.Id,
            x.FirstCustomerId,
            x.SecondCustomerId,
            x.PersonalOwnerId,
            x.CompanyId,
            x.Status
        }).ToListAsync(ct);
        var memberRows = await db.CustomerIdentityMergeMembers.AsNoTracking().Where(x => ids.Contains(x.CustomerId))
            .OrderBy(x => x.CustomerId).Select(x => new { x.CustomerId, x.ReviewId, x.Role }).ToListAsync(ct);

        if (relatedReviewRows.Any(x => x.PersonalOwnerId != owner || x.CompanyId != companyId))
            throw InconsistentAssociations();

        var notificationsByCustomer = notificationRows.GroupBy(x => x.CustomerId).ToDictionary(x => x.Key, x => x.ToArray());
        var associations = ids.Select(customerId =>
        {
            var jobs = notificationsByCustomer.GetValueOrDefault(customerId) ?? [];
            var jobSet = jobs.Select(x => x.Id).ToHashSet();
            return new CustomerMergeAssociations(customerId,
                bookingRows.Count(x => x.CustomerId == customerId),
                proposalRows.Count(x => x.CustomerId == customerId) + exceptionRows.Count(x => x.CustomerId == customerId),
                bookingRows.Count(x => x.CustomerId == customerId && x.CustomerLinkHash is not null),
                jobs.Length, jobs.Count(x => x.Status == NotificationStatus.Failed),
                inboxRows.Count(x => jobSet.Contains(x.JobId)),
                relatedReviewRows.Count(x => x.FirstCustomerId == customerId || x.SecondCustomerId == customerId));
        }).ToArray();

        var now = clock.GetUtcNow().UtcDateTime;
        var booked = bookingRows.Where(x => x.Status == ContextBookingStatus.Agendado).ToArray();
        var holds = proposalRows.Where(x => x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now &&
            bookingRows.Any(b => b.Id == x.BookingId && b.Status == ContextBookingStatus.Agendado)).ToArray();
        var bookingConflicts = OverlapCount(booked.Where(x => x.CustomerId == review.FirstCustomerId)
            .Select(x => (x.StartsAtUtc, x.EndsAtUtc)), booked.Where(x => x.CustomerId == review.SecondCustomerId)
            .Select(x => (x.StartsAtUtc, x.EndsAtUtc)));
        var companyBookingConflicts = companyId is null ? 0 : OverlapCount(
            bookingRows.Where(x => x.CustomerId == review.FirstCustomerId && x.Status != ContextBookingStatus.Cancelado &&
                !x.AllowCustomerOverlap).Select(x => (x.StartsAtUtc, x.EndsAtUtc)),
            bookingRows.Where(x => x.CustomerId == review.SecondCustomerId && x.Status != ContextBookingStatus.Cancelado &&
                !x.AllowCustomerOverlap).Select(x => (x.StartsAtUtc, x.EndsAtUtc)));
        var companyProposalConflicts = companyId is null ? 0 : OverlapCount(
            proposalRows.Where(x => x.CustomerId == review.FirstCustomerId && x.Status == BookingProposalStatus.Pending)
                .Select(x => (x.StartsAtUtc, x.EndsAtUtc)),
            proposalRows.Where(x => x.CustomerId == review.SecondCustomerId && x.Status == BookingProposalStatus.Pending)
                .Select(x => (x.StartsAtUtc, x.EndsAtUtc)));
        var firstSlots = booked.Where(x => x.CustomerId == review.FirstCustomerId)
            .Select(x => (x.StartsAtUtc, x.EndsAtUtc)).ToArray();
        var secondSlots = booked.Where(x => x.CustomerId == review.SecondCustomerId)
            .Select(x => (x.StartsAtUtc, x.EndsAtUtc)).Concat(holds.Where(x => x.CustomerId == review.SecondCustomerId)
                .Select(x => (x.StartsAtUtc, x.EndsAtUtc))).ToArray();
        var firstHolds = holds.Where(x => x.CustomerId == review.FirstCustomerId)
            .Select(x => (x.StartsAtUtc, x.EndsAtUtc)).ToArray();
        var secondHolds = holds.Where(x => x.CustomerId == review.SecondCustomerId)
            .Select(x => (x.StartsAtUtc, x.EndsAtUtc)).ToArray();
        var proposalConflicts = OverlapCount(firstHolds, secondSlots) + OverlapCount(firstSlots, secondHolds);

        var conflicts = new List<CustomerMergeConflict>();
        if (bookingConflicts > 0) conflicts.Add(new("ATENDIMENTOS_SOBREPOSTOS", bookingConflicts,
            "Existem atendimentos agendados dos dois cadastros em horários sobrepostos. Resolva cada atendimento antes da unificação."));
        if (proposalConflicts > 0) conflicts.Add(new("PROPOSTAS_SOBREPOSTAS", proposalConflicts,
            "Existem alternativas pendentes em horários sobrepostos entre os cadastros. A proposta não resolve o atendimento original."));
        if (companyBookingConflicts > 0) conflicts.Add(new("EXCLUSAO_ATENDIMENTO_EMPRESA", companyBookingConflicts,
            "A identidade escolhida faria a proteção de sobreposição dos atendimentos empresariais rejeitar esta unificação."));
        if (companyProposalConflicts > 0) conflicts.Add(new("EXCLUSAO_PROPOSTA_EMPRESA", companyProposalConflicts,
            "A identidade escolhida faria a proteção de sobreposição das propostas empresariais rejeitar esta unificação."));
        var otherPendingReviews = relatedReviewRows.Count(x => x.Id != review.Id && x.Status == CustomerDuplicateReviewStatus.Pending);
        if (otherPendingReviews > 0) conflicts.Add(new("OUTRA_REVISAO_PENDENTE", otherPendingReviews,
            "Resolva as outras revisões pendentes relacionadas antes da unificação."));
        if (memberRows.Count > 0) conflicts.Add(new("IDENTIDADE_JA_UNIFICADA", memberRows.Count,
            "Um dos cadastros já participa de outra identidade unificada."));

        var first = review.FirstCustomer;
        var second = review.SecondCustomer;
        var differing = new List<string>();
        if (first.Name != second.Name) differing.Add("name");
        if (first.Email != second.Email) differing.Add("email");
        if (first.Mobile != second.Mobile) differing.Add("mobile");
        if (first.Active != second.Active) differing.Add("active");
        ContextCustomer Source(Guid sourceId) => sourceId == first.Id ? first : second;
        var result = new ContextCustomerDto(survivorCustomerId,
            Source(fields.NameSourceCustomerId!.Value).Name,
            Source(fields.EmailSourceCustomerId!.Value).Email,
            Source(fields.MobileSourceCustomerId!.Value).Mobile,
            Source(fields.ActiveSourceCustomerId!.Value).Active);
        var snapshot = new CustomerMergeSnapshot(
            bookingRows.Select(x => (object)x).ToArray(),
            proposalRows.Select(x => (object)x).ToArray(),
            exceptionRows.Select(x => (object)x).ToArray(),
            exceptionDecisions.Select(x => (object)x).ToArray(),
            notificationRows.Select(x => (object)x).ToArray(),
            inboxRows.Select(x => (object)x).ToArray(),
            relatedReviewRows.Select(x => (object)x).ToArray(),
            memberRows.Select(x => (object)x).ToArray(), associations, conflicts);
        var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            contractVersion = "0.4",
            actor,
            companyId,
            reviewFingerprint,
            reviewId = review.Id,
            survivorCustomerId,
            fields,
            result,
            snapshot
        })));
        return new("0.4", review.Id, survivorCustomerId,
            ids.Single(x => x != survivorCustomerId), result, differing, associations, conflicts,
            reviewFingerprint, digest);
    }

    private async Task<CustomerDuplicateReview> LoadReviewAsync(Guid actor, Guid? companyId, Guid id,
        CancellationToken ct) =>
        await Scoped(companyId is null ? actor : null, companyId).Include(x => x.FirstCustomer)
            .Include(x => x.SecondCustomer).SingleOrDefaultAsync(x => x.Id == id, ct)
        ?? throw BusinessException.NotFound();

    private static void ValidateMergeInput(string? fingerprint, Guid survivorCustomerId,
        CustomerMergeFieldSources? fields)
    {
        if (fingerprint is not { Length: 64 } || !fingerprint.All(Uri.IsHexDigit) ||
            survivorCustomerId == Guid.Empty || fields is null ||
            fields.NameSourceCustomerId is not Guid name || name == Guid.Empty ||
            fields.EmailSourceCustomerId is not Guid email || email == Guid.Empty ||
            fields.MobileSourceCustomerId is not Guid mobile || mobile == Guid.Empty ||
            fields.ActiveSourceCustomerId is not Guid active || active == Guid.Empty)
            throw BusinessException.Invalid();
    }

    private static int OverlapCount(IEnumerable<(DateTime StartsAtUtc, DateTime EndsAtUtc)> first,
        IEnumerable<(DateTime StartsAtUtc, DateTime EndsAtUtc)> second)
    {
        var left = first.ToArray();
        var right = second.ToArray();
        return left.Sum(a => right.Count(b => a.StartsAtUtc < b.EndsAtUtc && b.StartsAtUtc < a.EndsAtUtc));
    }

    private static BusinessException InconsistentAssociations() => new(409, "UNIFICACAO_DADOS_INCONSISTENTES",
        "Não foi possível consultar associações consistentes. Solicite a revisão dos cadastros.");
}
