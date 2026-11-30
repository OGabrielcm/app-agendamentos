using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using static Agendamentos.Api.Seed.PersonalDemoAgenda;

namespace Agendamentos.Api.Seed;

/// <summary>
/// Massa de demonstração do profissional autônomo no staging sintético: seis meses de histórico e três semanas de
/// agenda, renovados a cada execução do seed. Só roda com SyntheticStaging:IndependentDemo=true. Tudo é
/// determinístico por data e horário, então cada execução apenas completa o que falta.
/// </summary>
public sealed partial class StagingSyntheticSeed
{
    private const string IndependentDemoFlagKey = "SyntheticStaging:IndependentDemo";
    private const int IndependentHistoryMonths = 6;
    private const int IndependentFutureDays = 21;
    private static readonly TimeOnly[] IndependentSlots =
    [
        new(9, 0), new(10, 30), new(13, 0), new(14, 30), new(16, 0), new(17, 30)
    ];
    private static readonly string[] IndependentCustomerNames =
    [
        "Ana Beatriz Costa", "Bruna Ferreira", "Camila Rocha", "Daniela Martins", "Eduarda Lima",
        "Fernanda Alves", "Gabriela Nunes", "Helena Duarte", "Isabela Ramos", "Juliana Prado",
        "Karina Melo", "Larissa Teixeira", "Mariana Lopes", "Natália Pires", "Olívia Campos",
        "Patrícia Moura", "Rafaela Barros", "Sabrina Cardoso", "Tatiane Freitas", "Vanessa Ribeiro",
        "Aline Gomes", "Beatriz Santana", "Carolina Vieira", "Débora Castro", "Elaine Monteiro",
        "Flávia Araújo", "Giovana Rezende", "Jéssica Moreira", "Lívia Batista", "Marcela Siqueira",
        "Paula Correia", "Renata Azevedo", "Simone Farias", "Thaís Macedo", "Viviane Porto",
        "Roberto Dias", "Lucas Andrade", "Pedro Henrique Sales", "Thiago Fonseca", "Marcos Vinícius Leal"
    ];
    private static readonly (string Name, int Minutes, decimal Price)[] IndependentServices =
    [
        ("Corte feminino", 60, 90m), ("Escova", 45, 60m), ("Hidratação", 60, 110m),
        ("Coloração", 90, 220m), ("Corte masculino", 30, 50m), ("Manicure", 45, 45m)
    ];
    private static readonly string[] IndependentMethods = ["Pix", "Pix", "Credito", "Debito", "Dinheiro"];
    private static readonly PersonalDemoAgendaOptions IndependentAgendaOptions = new(IndependentSlots, 55, IndependentMethods, 3,
        (_, index) => DemoId(0x82, index),
        [
            (4, new TimeOnly(14, 30), new TimeOnly(17, 30), "Curso de coloração"),
            (11, new TimeOnly(9, 0), new TimeOnly(12, 0), "Consulta médica")
        ],
        (_, date, start) => DemoId(0x87, checked(date.DayNumber * 1440 + start.Hour * 60 + start.Minute)));

    private async Task EnsureIndependentDemoAsync(IConfiguration configuration, CancellationToken ct)
    {
        if (!string.Equals(configuration[IndependentDemoFlagKey], "true", StringComparison.OrdinalIgnoreCase)) return;
        var owner = IndependentProfessional.Id;
        var now = clock.GetUtcNow().UtcDateTime;
        var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == owner, ct);
        if (account is null || !account.AccessEnabled || account.PendingInvitation || account.CanManageUsers ||
            !await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, owner, now, ct)) return;

        var customers = IndependentCustomerNames.Select((name, index) => new CustomerDefinition(DemoId(0x83, index + 1),
            null, owner, owner, name, $"staging.autonomo-cliente-{index + 1}@synthetic.invalid",
            $"119{index + 70000001:00000000}")).ToArray();
        var services = IndependentServices.Select((service, index) => new ServiceDefinition(DemoId(0x84, index + 1),
            null, owner, service.Name, service.Minutes, service.Price)).ToArray();
        foreach (var customer in customers) await EnsureCustomerAsync(customer, ct);
        foreach (var service in services) await EnsureServiceAsync(service, owner, ct);
        await EnsureIndependentProfileAsync(owner, now, ct);

        var agenda = new PersonalDemoAgenda(db, agendaClock, personalBookings, receipts, IndependentAgendaOptions, owner);
        var today = DateOnly.FromDateTime(agendaClock.LocalNow);
        await agenda.FinishStaleAsync(now, ct);
        await EnsureIndependentHistoryAsync(agenda, owner, today, customers, services, ct);
        await agenda.EnsureReceiptsAsync(today, now, customers.Select(x => (x.Id, x.Name)).ToArray(), ct);
        await EnsureIndependentExpensesAsync(owner, today, ct);
        await agenda.EnsureBlocksAsync(today, now, ct);
        await EnsureIndependentFutureAsync(agenda, owner, today, now, customers, services, ct);
    }

    private async Task EnsureIndependentProfileAsync(Guid owner, DateTime now, CancellationToken ct)
    {
        if (!await db.Set<ProfessionalProfile>().AnyAsync(x => x.UserId == owner, ct))
            db.Set<ProfessionalProfile>().Add(new ProfessionalProfile { UserId = owner, Profession = "Cabeleireira", UpdatedAtUtc = now });
        await db.Users.Where(x => x.Id == owner && x.PhoneNumber == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.PhoneNumber, "11987650008"), ct);
        if (!await db.Set<ProfessionalPaymentSettings>().AnyAsync(x => x.UserId == owner, ct))
            db.Set<ProfessionalPaymentSettings>().Add(new ProfessionalPaymentSettings
            {
                UserId = owner,
                PixKey = "pix.autonomo@synthetic.invalid",
                UpdatedAtUtc = now
            });
        if (!await db.Set<ProfessionalWorkingHours>().AnyAsync(x => x.UserId == owner, ct))
        {
            for (var day = (int)DayOfWeek.Tuesday; day <= (int)DayOfWeek.Saturday; day++)
            {
                db.Set<ProfessionalWorkingHours>().Add(new ProfessionalWorkingHours
                { UserId = owner, DayOfWeek = day, Position = 1, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(12, 0) });
                db.Set<ProfessionalWorkingHours>().Add(new ProfessionalWorkingHours
                { UserId = owner, DayOfWeek = day, Position = 2, StartTime = new TimeOnly(13, 0), EndTime = new TimeOnly(19, 0) });
            }
            var settings = await db.ContextBookingSettings.SingleOrDefaultAsync(x => x.UserId == owner, ct);
            if (settings is null)
                db.ContextBookingSettings.Add(new ContextBookingSettings { UserId = owner, WorkingHoursSavedAtUtc = now });
            else settings.WorkingHoursSavedAtUtc ??= now;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureIndependentHistoryAsync(PersonalDemoAgenda agenda, Guid owner, DateOnly today, CustomerDefinition[] customers,
        ServiceDefinition[] services, CancellationToken ct)
    {
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-IndependentHistoryMonths);
        var taken = (await db.ContextBookings.AsNoTracking()
                .Where(x => x.PersonalOwnerId == owner && x.Date >= first && x.Date < today)
                .Select(x => new { x.Date, x.StartTime, x.EndTime }).ToListAsync(ct))
            .Select(x => (x.Date, x.StartTime, x.EndTime)).ToList();
        taken.AddRange((await db.Set<PersonalTimeBlock>().AsNoTracking()
                .Where(x => x.OwnerId == owner && x.Date >= first && x.Date < today)
                .Select(x => new { x.Date, x.StartTime, x.EndTime }).ToListAsync(ct))
            .Select(x => (x.Date, x.StartTime, x.EndTime)));
        for (var month = first; month < today; month = month.AddMonths(1))
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            for (var date = month; date < month.AddMonths(1) && date < today; date = date.AddDays(1))
            {
                if (!WorkingDay(date)) continue;
                var busy = date.DayOfWeek == DayOfWeek.Saturday ? 850 : 650;
                for (var slot = 0; slot < IndependentSlots.Length; slot++)
                {
                    var hash = Hash(date, slot);
                    var start = IndependentSlots[slot];
                    var service = services[Service(hash, slot, services.Length)];
                    var end = start.AddMinutes(service.DurationMinutes);
                    if (hash >= busy || taken.Any(x => x.Date == date && x.StartTime < end && x.EndTime > start)) continue;
                    var customer = customers[agenda.Customer(hash, customers.Length)];
                    var status = hash % 17 == 0 ? ContextBookingStatus.NaoCompareceu :
                        hash % 19 == 0 ? ContextBookingStatus.Cancelado : ContextBookingStatus.Concluido;
                    var startsAt = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(start), agendaClock.Zone);
                    var booking = new ContextBooking
                    {
                        Id = DemoId(0x81, date.DayNumber * 10 + slot),
                        PersonalOwnerId = owner,
                        ProfessionalId = owner,
                        CustomerId = customer.Id,
                        IdentityCustomerId = customer.Id,
                        ServiceId = service.Id,
                        ServiceName = service.Name,
                        DurationMinutes = service.DurationMinutes,
                        Price = service.Price,
                        Date = date,
                        StartTime = start,
                        EndTime = end,
                        StartsAtUtc = startsAt,
                        EndsAtUtc = startsAt.AddMinutes(service.DurationMinutes),
                        CreatedAtUtc = startsAt.AddDays(-(hash % 9 + 1)),
                        ConfirmedAtUtc = hash % 3 == 0 ? startsAt.AddHours(-20) : null,
                        Status = status,
                        CancelledAtUtc = status == ContextBookingStatus.Cancelado ? startsAt.AddDays(-1) : null,
                        LateCancellation = status == ContextBookingStatus.Cancelado ? false : null
                    };
                    db.ContextBookings.Add(booking);
                    await financialSnapshots.CaptureAsync(owner, booking, null, ct);
                    taken.Add((date, start, end));
                }
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    private async Task EnsureIndependentExpensesAsync(Guid owner, DateOnly today, CancellationToken ct)
    {
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-IndependentHistoryMonths);
        for (var month = first; month <= today; month = month.AddMonths(1))
        {
            var key = month.Year * 100 + month.Month;
            var variable = (int)((long)key * 2654435761L % 120);
            foreach (var (index, day, category, description, cents) in new[]
            {
                (1, 5, "Aluguel", "Aluguel da sala", 85000L),
                (2, 10, "Internet", "Internet e telefone", 9990L),
                (3, 15, "Material", "Produtos e material de trabalho", 15000L + variable * 100),
                (4, 25, "Material", "Reposição de produtos", 8000L + variable * 60)
            })
            {
                var id = DemoId(0x85, key * 10 + index);
                if (await db.Set<PersonalExpense>().AnyAsync(x => x.Id == id, ct)) continue;
                var date = new DateOnly(month.Year, month.Month, Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
                var createdAt = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(11, 0)), agendaClock.Zone);
                db.Set<PersonalExpense>().Add(new PersonalExpense
                {
                    Id = id,
                    CommandId = DemoId(0x88, key * 10 + index),
                    PersonalOwnerId = owner,
                    CreatedById = owner,
                    AmountCents = cents,
                    OccurrenceDate = date,
                    Category = category,
                    Description = description,
                    CreatedAtUtc = createdAt
                });
                if (date <= today)
                    db.Set<PersonalExpensePayment>().Add(new PersonalExpensePayment
                    {
                        Id = DemoId(0x86, key * 10 + index),
                        CommandId = DemoId(0x89, key * 10 + index),
                        ExpenseId = id,
                        PersonalOwnerId = owner,
                        PaidById = owner,
                        PaidAtUtc = createdAt,
                        PaidOn = date
                    });
            }
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task EnsureIndependentFutureAsync(PersonalDemoAgenda agenda, Guid owner, DateOnly today, DateTime now, CustomerDefinition[] customers,
        ServiceDefinition[] services, CancellationToken ct)
    {
        for (var offset = 0; offset <= IndependentFutureDays; offset++)
        {
            var date = today.AddDays(offset);
            if (!WorkingDay(date)) continue;
            var busy = offset <= 7 ? 750 : offset <= 14 ? 500 : 300;
            for (var slot = 0; slot < IndependentSlots.Length; slot++)
            {
                var hash = Hash(date, slot);
                var start = IndependentSlots[slot];
                if (hash >= busy || TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(start), agendaClock.Zone) <= now.AddMinutes(30) ||
                    await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == owner && x.Date == date && x.StartTime == start, ct))
                    continue;
                try
                {
                    var created = await personalBookings.PersonalCreateAsync(owner, new CreateContextBookingInput(
                        customers[agenda.Customer(hash, customers.Length)].Id,
                        services[Service(hash, slot, services.Length)].Id, date, start), ct);
                    if (offset <= 2 && hash % 2 == 0)
                        await db.ContextBookings.Where(x => x.Id == created.Id)
                            .ExecuteUpdateAsync(x => x.SetProperty(b => b.ConfirmedAtUtc, now), ct);
                }
                catch (BusinessException) { }
                db.ChangeTracker.Clear();
            }
        }
    }
}
