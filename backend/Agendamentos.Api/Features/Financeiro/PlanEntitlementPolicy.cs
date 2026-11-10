using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Finance;

public static class PlanEntitlementPolicy
{
    public static readonly TimeSpan FinanceTrial = TimeSpan.FromDays(30);

    public static async Task<DateTime?> FinanceTrialEndsAsync(AppDbContext db, Guid userId, DateTime now,
        CancellationToken ct)
    {
        if (await db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.PersonalOwnerId == userId, ct)) return null;
        var created = await db.Users.Where(x => x.Id == userId).Select(x => (DateTime?)x.CreatedAtUtc).SingleOrDefaultAsync(ct);
        return created is DateTime value && value.Add(FinanceTrial) > now ? value.Add(FinanceTrial) : null;
    }

    public static async Task<bool> HasPersonalFinanceAsync(AppDbContext db, Guid userId, DateTime now,
        CancellationToken ct) =>
        await HasPersonalPaidCycleAsync(db, userId, now, ct) ||
        await db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.CompanyId != null && x.StartsAtUtc <= now &&
            x.EndsAtUtc > now && db.Empresas.Any(c => c.Id == x.CompanyId && c.ProprietarioId == userId), ct) ||
        await FinanceTrialEndsAsync(db, userId, now, ct) is not null;

    public static async Task EnsurePersonalFinanceAsync(AppDbContext db, Guid userId, DateTime now,
        CancellationToken ct)
    {
        if (!await HasPersonalFinanceAsync(db, userId, now, ct)) throw FinanceBlocked();
    }

    public static BusinessException FinanceBlocked() => new(403, "FINANCEIRO_BLOQUEADO",
        "O Financeiro está bloqueado sem plano pago ou teste vigente. A exportação dos seus dados continua liberada.");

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
