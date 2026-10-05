using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed record CustomerMergeFieldSources(string? Name, string? Email, string? Mobile, string? Active);
public sealed record CustomerMergePreviewInput(string? Fingerprint, Guid SurvivorCustomerId, CustomerMergeFieldSources? Fields);
public sealed record CustomerMergeAssociations(Guid CustomerId, int Bookings, int Proposals, int Links,
    int Notifications, int FailedNotifications, int InboxEntries, int Reviews);
public sealed record CustomerMergeConflict(string Code, int Count, string Message);
public sealed record CustomerMergePreview(string ContractVersion, Guid ReviewId, Guid SurvivorCustomerId,
    Guid SourceCustomerId, ContextCustomerDto Result, IReadOnlyList<string> DifferingFields,
    IReadOnlyList<CustomerMergeAssociations> Associations, IReadOnlyList<CustomerMergeConflict> Conflicts, string Fingerprint);

public sealed partial class CustomerDuplicateReviewService
{
    public async Task<CustomerMergePreview> MergePreviewAsync(Guid actor, Guid? companyId, Guid id,
        CustomerMergePreviewInput input, CancellationToken ct)
    {
        if (input.Fingerprint is not { Length: 64 } fingerprint || !fingerprint.All(Uri.IsHexDigit) ||
            input.Fields is not { } fields || !ValidSource(fields.Name) || !ValidSource(fields.Email) ||
            !ValidSource(fields.Mobile) || !ValidSource(fields.Active)) throw BusinessException.Invalid();
        CustomerMergePreview result;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await EnsureManagerAsync(actor, companyId, ct);
            var review = await Scoped(companyId is null ? actor : null, companyId).AsNoTracking()
                .Include(x => x.FirstCustomer).Include(x => x.SecondCustomer).SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw BusinessException.NotFound();
            ValidateReferences(review, actor, companyId);
            if (review.Status != CustomerDuplicateReviewStatus.Pending ||
                !string.Equals(Map(review, actor, companyId).Fingerprint, fingerprint, StringComparison.Ordinal))
                throw new BusinessException(409, "REVISAO_CLIENTES_REVISAR",
                    "A revisão ou os dados dos clientes mudaram. Consulte as revisões antes de preparar outra prévia.");
            if (input.SurvivorCustomerId != review.FirstCustomerId && input.SurvivorCustomerId != review.SecondCustomerId)
                throw BusinessException.Invalid();
            var owner = companyId is null ? actor : (Guid?)null;
            var customerIds = new[] { review.FirstCustomerId, review.SecondCustomerId };
            var bookings = db.ContextBookings.AsNoTracking().Where(x => customerIds.Contains(x.CustomerId));
            var bookingIds = bookings.Select(x => x.Id);
            var seriesIds = bookings.Where(x => x.SeriesId != null).Select(x => x.SeriesId!.Value);
            var proposals = db.BookingChangeProposals.AsNoTracking().Where(x => customerIds.Contains(x.CustomerId) ||
                bookingIds.Contains(x.BookingId));
            var proposalIds = proposals.Select(x => x.Id);
            var notifications = db.NotificationJobs.AsNoTracking().Where(x => customerIds.Contains(x.CustomerId) ||
                x.BookingId != null && bookingIds.Contains(x.BookingId.Value) ||
                x.ProposalId != null && proposalIds.Contains(x.ProposalId.Value) ||
                x.SeriesId != null && seriesIds.Contains(x.SeriesId.Value));
            var relatedReviews = db.CustomerDuplicateReviews.AsNoTracking().Where(x =>
                customerIds.Contains(x.FirstCustomerId) || customerIds.Contains(x.SecondCustomerId));
            if (await bookings.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                    x.Service.PersonalOwnerId != owner || x.Service.CompanyId != companyId, ct) ||
                await proposals.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                    x.Booking.PersonalOwnerId != owner || x.Booking.CompanyId != companyId ||
                    x.CustomerId != x.Booking.CustomerId || !customerIds.Contains(x.CustomerId), ct) ||
                await notifications.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                    !customerIds.Contains(x.CustomerId) ||
                    x.BookingId != null && (x.Booking!.PersonalOwnerId != owner || x.Booking.CompanyId != companyId ||
                        x.Booking.CustomerId != x.CustomerId) ||
                    x.ProposalId != null && (x.Proposal!.PersonalOwnerId != owner || x.Proposal.CompanyId != companyId ||
                        x.Proposal.CustomerId != x.CustomerId || x.Proposal.BookingId != x.BookingId) ||
                    x.SeriesId != null && (!db.ContextBookings.Any(b => b.SeriesId == x.SeriesId && b.CustomerId == x.CustomerId &&
                        b.PersonalOwnerId == owner && b.CompanyId == companyId) ||
                        db.ContextBookings.Any(b => b.SeriesId == x.SeriesId && (b.CustomerId != x.CustomerId ||
                            b.PersonalOwnerId != owner || b.CompanyId != companyId))), ct) ||
                await relatedReviews.AnyAsync(x => x.PersonalOwnerId != owner || x.CompanyId != companyId ||
                    x.FirstCustomer.PersonalOwnerId != owner || x.FirstCustomer.CompanyId != companyId ||
                    x.SecondCustomer.PersonalOwnerId != owner || x.SecondCustomer.CompanyId != companyId, ct))
                throw new BusinessException(409, "UNIFICACAO_DADOS_INCONSISTENTES",
                    "Não foi possível consultar associações consistentes. Solicite a revisão dos cadastros.");
            var associations = new List<CustomerMergeAssociations>();
            foreach (var customerId in customerIds)
            {
                var customerJobs = notifications.Where(x => x.CustomerId == customerId);
                associations.Add(new(customerId,
                    await bookings.CountAsync(x => x.CustomerId == customerId, ct),
                    await proposals.CountAsync(x => x.CustomerId == customerId, ct),
                    await bookings.CountAsync(x => x.CustomerId == customerId && x.CustomerLinkHash != null, ct),
                    await customerJobs.CountAsync(ct),
                    await customerJobs.CountAsync(x => x.Status == NotificationStatus.Failed, ct),
                    await db.LocalInboxEntries.CountAsync(x => customerJobs.Select(n => n.Id).Contains(x.JobId), ct),
                    await relatedReviews.CountAsync(x => x.FirstCustomerId == customerId || x.SecondCustomerId == customerId, ct)));
            }
            var scheduled = bookings.Where(x => x.Status == ContextBookingStatus.Agendado)
                .Select(x => new { x.CustomerId, x.StartsAtUtc, x.EndsAtUtc });
            var now = clock.GetUtcNow().UtcDateTime;
            var held = proposals.Where(x => x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now &&
                    x.Booking.Status == ContextBookingStatus.Agendado)
                .Select(x => new { x.CustomerId, x.StartsAtUtc, x.EndsAtUtc });
            var firstBooked = scheduled.Where(x => x.CustomerId == review.FirstCustomerId);
            var secondBooked = scheduled.Where(x => x.CustomerId == review.SecondCustomerId);
            var bookingConflicts = await (from first in firstBooked
                                          from second in secondBooked
                                          where first.StartsAtUtc < second.EndsAtUtc && second.StartsAtUtc < first.EndsAtUtc
                                          select first.CustomerId).CountAsync(ct);
            var firstHeld = held.Where(x => x.CustomerId == review.FirstCustomerId);
            var secondHeld = held.Where(x => x.CustomerId == review.SecondCustomerId);
            var proposalConflicts = await (from first in firstHeld
                                           from second in secondBooked.Concat(secondHeld)
                                           where first.StartsAtUtc < second.EndsAtUtc && second.StartsAtUtc < first.EndsAtUtc
                                           select first.CustomerId).CountAsync(ct) +
                await (from first in firstBooked
                       from second in secondHeld
                       where first.StartsAtUtc < second.EndsAtUtc && second.StartsAtUtc < first.EndsAtUtc
                       select first.CustomerId).CountAsync(ct);
            var conflicts = new List<CustomerMergeConflict>();
            if (bookingConflicts > 0) conflicts.Add(new("ATENDIMENTOS_SOBREPOSTOS", bookingConflicts,
                "Existem atendimentos agendados dos dois cadastros em horários sobrepostos. Resolva cada atendimento antes da unificação."));
            if (proposalConflicts > 0) conflicts.Add(new("PROPOSTAS_SOBREPOSTAS", proposalConflicts,
                "Existem alternativas pendentes em horários sobrepostos entre os cadastros. A proposta não resolve o atendimento original."));
            var firstCustomer = review.FirstCustomer;
            var secondCustomer = review.SecondCustomer;
            var differences = new List<string>();
            if (firstCustomer.Name != secondCustomer.Name) differences.Add("name");
            if (firstCustomer.Email != secondCustomer.Email) differences.Add("email");
            if (firstCustomer.Mobile != secondCustomer.Mobile) differences.Add("mobile");
            if (firstCustomer.Active != secondCustomer.Active) differences.Add("active");
            ContextCustomer Source(string? source) => source == "First" ? firstCustomer : secondCustomer;
            var proposed = new ContextCustomerDto(input.SurvivorCustomerId, Source(fields.Name).Name,
                Source(fields.Email).Email, Source(fields.Mobile).Mobile, Source(fields.Active).Active);
            var previewFingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            {
                contractVersion = "0.1",
                actor,
                companyId,
                fingerprint,
                input.SurvivorCustomerId,
                fields,
                proposed,
                associations,
                conflicts
            })));
            result = new("0.1", review.Id, input.SurvivorCustomerId,
                customerIds.Single(x => x != input.SurvivorCustomerId), proposed, differences, associations, conflicts, previewFingerprint);
            await transaction.CommitAsync(ct);
        }
        await EnsureManagerAsync(actor, companyId, ct);
        return result;
    }

    private static bool ValidSource(string? source) => source is "First" or "Second";
}
