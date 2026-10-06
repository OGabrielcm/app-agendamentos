using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Finance;

public static class PlanEntitlementPolicy
{
    public static async Task<bool> HasPersonalPaidCycleAsync(AppDbContext db, Guid userId,
        DateTime now, CancellationToken ct) =>
        await db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.PersonalOwnerId == userId &&
            x.StartsAtUtc <= now && x.EndsAtUtc > now, ct);

    public static async Task<bool> CompanyOperationEnabledAsync(AppDbContext db, Empresa company,
        DateTime now, CancellationToken ct)
    {
        var cycles = await CompanyCyclesAsync(db, company.Id, ct);
        var limit = PlanEntitlementService.Active(cycles, now)?.SpaceLimit ?? company.LimiteEspacos;
        return PlanEntitlementService.Operational(company, cycles, now) &&
            await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == company.Id && x.Ativo, ct) <= limit;
    }

    public static async Task<int> CompanySpaceLimitAsync(AppDbContext db, Empresa company,
        DateTime now, CancellationToken ct) =>
        PlanEntitlementService.Active(await CompanyCyclesAsync(db, company.Id, ct), now)?.SpaceLimit ?? company.LimiteEspacos;

    public static async Task EnsureExistingCycleAllowsInvitationsAsync(AppDbContext db, Empresa company,
        DateTime now, CancellationToken ct)
    {
        var cycles = await CompanyCyclesAsync(db, company.Id, ct);
        if (cycles.Length > 0 && !await CompanyOperationEnabledAsync(db, company, now, ct))
            throw new BusinessException(409, "ASSINATURA_INATIVA",
                "O plano não permite novos convites. Confira a vigência e a seleção de espaços; consulta e resolução continuam disponíveis.");
    }

    internal static Task<SubscriptionPaidCycle[]> CompanyCyclesAsync(AppDbContext db,
        Guid companyId, CancellationToken ct) =>
        db.Set<SubscriptionPaidCycle>().AsNoTracking().Where(x => x.CompanyId == companyId)
            .OrderByDescending(x => x.StartsAtUtc).ToArrayAsync(ct);
}
