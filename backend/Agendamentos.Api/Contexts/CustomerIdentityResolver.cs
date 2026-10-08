using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

internal static class CustomerIdentityResolver
{
    public static async Task EnsureProjectionAsync(AppDbContext db, Guid customerId,
        Guid identityCustomerId, Guid? personalOwnerId, Guid? companyId, CancellationToken ct)
    {
        if (await ResolveAsync(db, customerId, personalOwnerId, companyId, ct) == identityCustomerId) return;
        throw new BusinessException(409, "IDENTIDADE_CLIENTE_INCONSISTENTE",
            "A identidade do cliente precisa ser revisada antes de continuar.");
    }

    public static async Task<Guid> ResolveAsync(AppDbContext db, Guid customerId, Guid? personalOwnerId,
        Guid? companyId, CancellationToken ct)
    {
        var member = await db.CustomerIdentityMergeMembers.AsNoTracking().Where(x => x.CustomerId == customerId)
            .Select(x => new
            {
                x.Role,
                x.Review.Status,
                x.Review.SurvivorCustomerId,
                CustomerPersonalOwnerId = x.Customer.PersonalOwnerId,
                CustomerCompanyId = x.Customer.CompanyId,
                ReviewPersonalOwnerId = x.Review.PersonalOwnerId,
                ReviewCompanyId = x.Review.CompanyId
            }).SingleOrDefaultAsync(ct);
        if (member is null) return customerId;
        if (member.Status != CustomerDuplicateReviewStatus.Merged ||
            member.CustomerPersonalOwnerId != personalOwnerId || member.CustomerCompanyId != companyId ||
            member.ReviewPersonalOwnerId != personalOwnerId || member.ReviewCompanyId != companyId ||
            member.SurvivorCustomerId is not Guid survivorId)
            throw new BusinessException(409, "IDENTIDADE_CLIENTE_INCONSISTENTE",
                "A identidade do cliente precisa ser revisada antes de continuar.");
        return member.Role == CustomerIdentityMergeRole.Source ? survivorId : customerId;
    }
}
