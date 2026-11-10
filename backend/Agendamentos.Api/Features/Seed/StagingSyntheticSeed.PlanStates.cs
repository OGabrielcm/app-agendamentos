using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Agendamentos.Api.Seed;

public sealed partial class StagingSyntheticSeed
{
    public const string PlanStatesPasswordKey = "SyntheticStaging:PlanStatesPassword";
    private static readonly Guid ExpiredPaidCycleId = Guid.Parse("90000000-0000-4000-8000-000000000003");
    private const string ExpiredPaidCycleEvidence = "staging-sintetico-plano-vencido";

    private static readonly PlanStateAccount[] PlanStateAccounts =
    [
        new(new(Guid.Parse("10000000-0000-4000-8000-000000000009"), "staging.plan.free29@synthetic.invalid",
            "QA SINTÉTICO Plano Grátis 29", PlanStatesPasswordKey), 29, false, true),
        new(new(Guid.Parse("10000000-0000-4000-8000-000000000010"), "staging.plan.free30@synthetic.invalid",
            "QA SINTÉTICO Plano Grátis 30", PlanStatesPasswordKey), 30, false, false),
        new(new(Guid.Parse("10000000-0000-4000-8000-000000000011"), "staging.plan.expired@synthetic.invalid",
            "QA SINTÉTICO Plano Pago Vencido", PlanStatesPasswordKey), 0, true, false)
    ];

    private static readonly TimeOnly[] PlanStateSlots = Enumerable.Range(0, 8)
        .Select(index => new TimeOnly(9, 0).AddMinutes(30 * index)).ToArray();

    private async Task EnsurePlanStatesAsync(IConfiguration configuration, CancellationToken ct)
    {
        var password = configuration[PlanStatesPasswordKey];
        if (!IsAcceptablePassword(password)) return;
        var targetMonth = new DateOnly(agendaClock.LocalNow.Year, agendaClock.LocalNow.Month, 1).AddMonths(1);
        foreach (var (state, index) in PlanStateAccounts.Select((state, index) => (state, index)))
        {
            await EnsureAccountAsync(state.Account, password!, ct);
            var createdAt = clock.GetUtcNow().UtcDateTime.AddDays(state.FinanceTrial ? -1 : -60);
            await db.Users.Where(x => x.Id == state.Account.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.CreatedAtUtc, createdAt), ct);
            var customer = new CustomerDefinition(DemoId(0x52, index + 1), null, state.Account.Id, state.Account.Id,
                "QA SINTÉTICO — Cliente do plano", $"staging.plan-cliente-{index + 1}@synthetic.invalid",
                $"00000000{index + 201}");
            var service = new ServiceDefinition(DemoId(0x62, index + 1), null, state.Account.Id,
                "QA SINTÉTICO — Atendimento do plano", 30, 50m);
            await EnsureCustomerAsync(customer, ct);
            await EnsureServiceAsync(service, state.Account.Id, ct);
            if (state.Expired)
                await EnsureExpiredPaidCycleAsync(state.Account.Id, ct);
            else if (!await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, state.Account.Id,
                clock.GetUtcNow().UtcDateTime, ct))
                await FillMonthAsync(state.Account.Id, customer.Id, service.Id, targetMonth, state.MonthlyBookings, ct);
        }
    }

    private async Task FillMonthAsync(Guid owner, Guid customerId, Guid serviceId, DateOnly month, int target,
        CancellationToken ct)
    {
        var next = month.AddMonths(1);
        var used = await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == owner && x.Date >= month &&
            x.Date < next && x.Status != ContextBookingStatus.Cancelado, ct);
        for (var date = month; date < next && used < target; date = date.AddDays(1))
        {
            if (date.DayOfWeek == DayOfWeek.Sunday) continue;
            foreach (var start in PlanStateSlots)
            {
                if (used >= target) break;
                try
                {
                    await personalBookings.PersonalCreateAsync(owner,
                        new CreateContextBookingInput(customerId, serviceId, date, start), ct);
                    used++;
                }
                catch (BusinessException error) when (RetryBooking(error) || error.Code == "HORARIO_BLOQUEADO")
                {
                    db.ChangeTracker.Clear();
                    if (error.Code == "LIMITE_AGENDAMENTOS") return;
                }
            }
        }
        if (used < target)
            throw new InvalidOperationException("Não foi possível completar o mês sintético do plano gratuito.");
    }

    private async Task EnsureExpiredPaidCycleAsync(Guid owner, CancellationToken ct)
    {
        var cycles = db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters();
        var existing = await cycles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ExpiredPaidCycleId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (existing is not null)
        {
            if (existing.PersonalOwnerId != owner || existing.CompanyId is not null ||
                existing.Origin != PaidCycleOrigin.SyntheticTest || existing.EvidenceReference != ExpiredPaidCycleEvidence ||
                existing.EndsAtUtc > now)
                throw new InvalidOperationException("O ciclo pago vencido sintético diverge; nenhuma alteração foi aplicada.");
            return;
        }
        if (await cycles.AnyAsync(x => x.PersonalOwnerId == owner, ct))
            throw new InvalidOperationException("A conta do plano vencido já possui outro ciclo pago.");
        db.Set<SubscriptionPaidCycle>().Add(new SubscriptionPaidCycle
        {
            Id = ExpiredPaidCycleId,
            PersonalOwnerId = owner,
            StartsAtUtc = now.AddDays(-60),
            EndsAtUtc = now.AddDays(-30),
            RecordedAtUtc = now,
            Origin = PaidCycleOrigin.SyntheticTest,
            EvidenceReference = ExpiredPaidCycleEvidence
        });
        await db.SaveChangesAsync(ct);
    }

    private sealed record PlanStateAccount(AccountDefinition Account, int MonthlyBookings, bool Expired,
        bool FinanceTrial);
}
