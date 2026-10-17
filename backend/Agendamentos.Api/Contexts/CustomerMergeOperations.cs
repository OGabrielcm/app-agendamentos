using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed partial class CustomerDuplicateReviewService
{
    public async Task<CustomerDuplicateReviewItem> GetAsync(Guid actor, Guid? companyId, Guid id,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await EnsureManagerAsync(actor, companyId, ct);
        var review = await LoadReviewAsync(actor, companyId, id, ct);
        ValidateReferences(review, actor, companyId);
        var result = Map(review, actor, companyId);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<CustomerDuplicateReviewItem> ConfirmMergeAsync(Guid actor, Guid? companyId, Guid id,
        CustomerMergeConfirmationInput input, CancellationToken ct)
    {
        ValidateMergeInput(input.ReviewFingerprint, input.SurvivorCustomerId, input.Fields);
        if (input.PreviewDigest is not { Length: 64 } digest || !digest.All(Uri.IsHexDigit))
            throw BusinessException.Invalid();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await EnsureManagerAsync(actor, companyId, ct);
            var review = await LoadReviewAsync(actor, companyId, id, ct);
            ValidateReferences(review, actor, companyId);
            var fields = input.Fields!;
            if (review.Status == CustomerDuplicateReviewStatus.Merged)
            {
                if (review.SurvivorCustomerId != input.SurvivorCustomerId ||
                    review.NameSourceCustomerId != fields.NameSourceCustomerId ||
                    review.EmailSourceCustomerId != fields.EmailSourceCustomerId ||
                    review.MobileSourceCustomerId != fields.MobileSourceCustomerId ||
                    review.ActiveSourceCustomerId != fields.ActiveSourceCustomerId)
                    throw MergeChanged();
                var existing = Map(review, actor, companyId);
                await transaction.CommitAsync(ct);
                return existing;
            }

            if (review.Status != CustomerDuplicateReviewStatus.Pending ||
                !string.Equals(Map(review, actor, companyId).ReviewFingerprint, input.ReviewFingerprint,
                    StringComparison.Ordinal))
                throw MergeChanged();
            var lockedCustomers = await db.ContextCustomers.FromSqlInterpolated(
                    $"SELECT * FROM \"ClientesContextuais\" WHERE \"Id\" IN ({review.FirstCustomerId}, {review.SecondCustomerId}) ORDER BY \"Id\" FOR UPDATE")
                .ToListAsync(ct);
            if (lockedCustomers.Count != 2) throw MergeChanged();
            var preview = await BuildMergePreviewAsync(actor, companyId, review, input.ReviewFingerprint!,
                input.SurvivorCustomerId, fields, ct);
            if (!string.Equals(preview.PreviewDigest, digest, StringComparison.Ordinal) || preview.Conflicts.Count != 0)
                throw MergeChanged();

            var sourceCustomerId = preview.SourceCustomerId;
            var survivor = input.SurvivorCustomerId == review.FirstCustomerId ? review.FirstCustomer : review.SecondCustomer;
            survivor.Name = (fields.NameSourceCustomerId == review.FirstCustomerId ? review.FirstCustomer : review.SecondCustomer).Name;
            survivor.Email = (fields.EmailSourceCustomerId == review.FirstCustomerId ? review.FirstCustomer : review.SecondCustomer).Email;
            survivor.Mobile = (fields.MobileSourceCustomerId == review.FirstCustomerId ? review.FirstCustomer : review.SecondCustomer).Mobile;
            survivor.Active = (fields.ActiveSourceCustomerId == review.FirstCustomerId ? review.FirstCustomer : review.SecondCustomer).Active;

            var now = clock.GetUtcNow().UtcDateTime;
            review.SurvivorCustomerId = input.SurvivorCustomerId;
            review.NameSourceCustomerId = fields.NameSourceCustomerId;
            review.EmailSourceCustomerId = fields.EmailSourceCustomerId;
            review.MobileSourceCustomerId = fields.MobileSourceCustomerId;
            review.ActiveSourceCustomerId = fields.ActiveSourceCustomerId;
            review.Status = CustomerDuplicateReviewStatus.Merged;
            review.DecidedAtUtc = now;
            review.DecidedById = actor;
            db.CustomerIdentityMergeMembers.AddRange(
                new CustomerIdentityMergeMember
                {
                    CustomerId = sourceCustomerId,
                    ReviewId = review.Id,
                    Role = CustomerIdentityMergeRole.Source
                },
                new CustomerIdentityMergeMember
                {
                    CustomerId = input.SurvivorCustomerId,
                    ReviewId = review.Id,
                    Role = CustomerIdentityMergeRole.Survivor
                });
            await db.ContextBookings.Where(x => x.CustomerId == sourceCustomerId).ExecuteUpdateAsync(
                update => update.SetProperty(x => x.IdentityCustomerId, input.SurvivorCustomerId), ct);
            await db.BookingChangeProposals.Where(x => x.CustomerId == sourceCustomerId).ExecuteUpdateAsync(
                update => update.SetProperty(x => x.IdentityCustomerId, input.SurvivorCustomerId), ct);
            if (companyId is not null)
                await db.CompanyBookingExceptionProposals.Where(x => x.CustomerId == sourceCustomerId).ExecuteUpdateAsync(
                    update => update.SetProperty(x => x.IdentityCustomerId, input.SurvivorCustomerId), ct);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                EmpresaId = companyId,
                Action = "ClienteSemelhante.Unificado",
                ResourceId = review.Id,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await db.Entry(review).ReloadAsync(ct);
            await db.Entry(review.FirstCustomer).ReloadAsync(ct);
            await db.Entry(review.SecondCustomer).ReloadAsync(ct);
            await EnsureManagerAsync(actor, companyId, ct);
            var result = Map(review, actor, companyId);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw MergeChanged();
        }
    }

    private static BusinessException MergeChanged() => new(409, "UNIFICACAO_REVALIDAR",
        "A revisão, as associações ou a agenda mudaram. Atualize a revisão e prepare uma nova prévia.");
}
