using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Finance;

public sealed record PaidCycleDto(Guid Id, DateTime StartsAtUtc, DateTime EndsAtUtc,
    string Origin, int? SpaceLimit);
public sealed record PlanEntitlementDto(string Context, string State, DateTime EvaluatedAtUtc,
    PaidCycleDto? PaidCycle, int? MonthlyBookingLimit, int? SpaceLimit,
    bool CanCreateBookings, bool CanCreateInvitations, bool CanCreateFinancialEntries,
    bool CanReadFinancialHistory, bool CanExportFinancialData, bool CanGeneratePaidFinancialReport,
    string DebtState, IReadOnlyList<string> PendingReasons, Guid? BenefitFromCompanyId = null,
    DateTime? FinanceTrialEndsAtUtc = null);

public sealed class PlanEntitlementService(AppDbContext db, CompanyService companies, TimeProvider clock)
{
    public const int FreeMonthlyBookingLimit = 30;

    public async Task<PlanEntitlementDto> PersonalAsync(Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.Forbidden();
        var now = clock.GetUtcNow().UtcDateTime;
        var cycles = await db.Set<SubscriptionPaidCycle>().AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor).OrderByDescending(x => x.StartsAtUtc).ToArrayAsync(ct);
        var active = Active(cycles, now);
        var benefit = await db.Set<SubscriptionPaidCycle>().AsNoTracking()
            .Where(x => x.CompanyId != null && x.StartsAtUtc <= now && x.EndsAtUtc > now &&
                db.Empresas.Any(company => company.Id == x.CompanyId && company.ProprietarioId == actor))
            .OrderBy(x => x.CompanyId).FirstOrDefaultAsync(ct);
        var trial = active is null && benefit is null ? await PlanEntitlementPolicy.FinanceTrialEndsAsync(db, actor, now, ct) : null;
        var financial = active is not null || benefit is not null || trial is not null;
        var state = active is not null ? "Paid" : cycles.Any(x => x.EndsAtUtc <= now) ? "Expired" : "Free";
        var reasons = Reasons(active ?? benefit, state, false);
        return new("Personal", state, now, Map(active), active is null ? FreeMonthlyBookingLimit : null,
            null, true, false, financial, financial, true, financial, "Unknown", reasons, benefit?.CompanyId, trial);
    }

    public async Task<PlanEntitlementDto> CompanyAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        await companies.GetAsync(actor, companyId, ct);
        var company = await db.Empresas.AsNoTracking().SingleAsync(x => x.Id == companyId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var cycles = await PlanEntitlementPolicy.CompanyCyclesAsync(db, companyId, ct);
        var active = Active(cycles, now);
        var limit = active?.SpaceLimit ?? company.LimiteEspacos;
        var needsSpaces = await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == companyId && x.Ativo, ct) > limit;
        var operational = Operational(company, cycles, now) && !needsSpaces;
        var owner = company.ProprietarioId == actor;
        var professional = await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId &&
            x.UsuarioId == actor && x.Estado == EstadoVinculo.Ativo && x.Papel == PapelVinculo.Profissional, ct);
        var manageAgenda = owner || await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct);
        var readFinance = owner || await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.FinanceiroDashboardLer, ct);
        var exportFinance = owner || await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.FinanceiroRelatoriosExportar, ct);
        var writeFinance = owner || await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct) ||
            await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.FinanceiroDespesasGerir, ct);
        var state = active is not null ? needsSpaces ? "NeedsSpaceSelection" : "Paid" : company.PilotoAtivo ? "AdministrativePilot" :
            cycles.Any(x => x.EndsAtUtc <= now) ? "Expired" : company.AssinaturaAtiva ? "Unverified" : "Inactive";
        return new("Company", state, now, Map(active), null, active?.SpaceLimit ?? company.LimiteEspacos,
            operational && (manageAgenda || professional), owner && !needsSpaces && (operational || cycles.Length == 0),
            active is not null && writeFinance, readFinance, exportFinance, active is not null && exportFinance,
            "Unknown", Reasons(active, state, true, needsSpaces));
    }

    internal static bool Operational(Empresa company, IReadOnlyList<SubscriptionPaidCycle> cycles, DateTime now) =>
        Operational(company.PilotoAtivo, cycles, now);

    internal static bool Operational(bool pilotActive, IReadOnlyList<SubscriptionPaidCycle> cycles, DateTime now) =>
        pilotActive || Active(cycles, now) is not null;

    internal static SubscriptionPaidCycle? Active(IEnumerable<SubscriptionPaidCycle> cycles, DateTime now) =>
        cycles.SingleOrDefault(x => x.StartsAtUtc <= now && x.EndsAtUtc > now);

    private static PaidCycleDto? Map(SubscriptionPaidCycle? cycle) => cycle is null ? null :
        new(cycle.Id, cycle.StartsAtUtc, cycle.EndsAtUtc, cycle.Origin.ToString(), cycle.SpaceLimit);

    private static IReadOnlyList<string> Reasons(SubscriptionPaidCycle? active, string state, bool company, bool needsSpaces = false)
    {
        var result = new List<string> { "PAYMENT_INTEGRATION_PENDING" };
        if (company) result.Add("DEBT_STATUS_UNKNOWN");
        if (needsSpaces) result.Add("SPACE_SELECTION_REQUIRED");
        if (state == "Unverified") result.Add("LEGACY_SUBSCRIPTION_UNVERIFIED");
        if (state == "Expired") result.Add("PAID_CYCLE_EXPIRED");
        if (active?.Origin == PaidCycleOrigin.SyntheticTest) result.Add("SYNTHETIC_PAYMENT_FACT");
        return result;
    }
}
