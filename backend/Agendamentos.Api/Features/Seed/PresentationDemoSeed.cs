using System.Security.Cryptography;
using System.Text;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Seed;

/// <summary>
/// Comando único da apresentação (ADR-99): preenche uma conta de demonstração, indicada por e-mail, com uma
/// barbearia fictícia — seis meses de histórico, despesas e três semanas de agenda. Só aceita conta comum,
/// ativa, com e-mail confirmado e plano pago vigente liberado com a referência "conta demo", e recusa se a conta já tiver clientes, serviços ou despesas
/// que não vieram deste comando. Clientes usam e-mails .invalid e telefones (11) 00000-00NN, que não existem: nem e-mail nem WhatsApp chegam a alguém. Rodar de
/// novo só completa o que falta até a data do dia.
/// </summary>
public static class PresentationDemoCommand
{
    public const string CommandName = "seed-presentation-demo";
    public const string ConfirmationArgument = "--confirm-presentation-demo";

    public static async Task<int> RunAsync(string[] args, PresentationDemoSeed seed, CancellationToken ct = default)
    {
        if (args.Length != 3 || args[0] != CommandName || args[2] != ConfirmationArgument)
        {
            Console.Error.WriteLine($"Uso: {CommandName} <e-mail da conta demo> {ConfirmationArgument}");
            return 2;
        }
        try
        {
            var result = await seed.RunAsync(args[1], ct);
            Console.WriteLine($"Massa de demonstração pronta: {result.Customers} clientes, {result.Services} serviços, " +
                $"{result.PastBookings} atendimentos passados, {result.FutureBookings} futuros, {result.Receipts} recebimentos, " +
                $"{result.Expenses} despesas.");
            return 0;
        }
        catch (PresentationDemoRefusedException error)
        {
            Console.Error.WriteLine(error.Message);
            return 3;
        }
    }
}

public sealed class PresentationDemoRefusedException(string message) : Exception(message);

public sealed record PresentationDemoResult(int Customers, int Services, int PastBookings, int FutureBookings,
    int Receipts, int Expenses);

public sealed class PresentationDemoSeed(AppDbContext db, UserManager<Usuario> users, AgendaClock agendaClock,
    ContextCustomerService customerService, ContextServiceService serviceService, ContextBookingService bookings,
    BookingFinancialSnapshotService financialSnapshots, ManualBookingReceiptService receipts, TimeProvider clock)
{
    public const string CustomerEmailDomain = "@demo.atendaly.invalid";
    public const string DemoMarker = "conta demo";
    private const int HistoryMonths = 6;
    private const int FutureDays = 21;
    private static readonly TimeOnly[] Slots =
    [
        new(9, 0), new(10, 0), new(11, 0), new(13, 0), new(14, 0), new(15, 0), new(16, 0), new(17, 0), new(18, 0)
    ];
    private static readonly string[] CustomerNames =
    [
        "Rafael Souza", "Bruno Carvalho", "Diego Martins", "Felipe Araújo", "Gustavo Ribeiro",
        "Henrique Lopes", "Igor Fernandes", "João Pedro Alves", "Leonardo Castro", "Matheus Oliveira",
        "Nicolas Pereira", "Otávio Mendes", "Paulo Vitor Silva", "Renan Costa", "Samuel Rocha",
        "Thiago Barbosa", "Vinícius Gomes", "Wesley Santos", "André Moreira", "Caio Teixeira",
        "Daniel Freitas", "Eduardo Nunes", "Fábio Monteiro", "Gabriel Duarte", "Hugo Batista",
        "Juliano Prado", "Kaique Ramos", "Lucas Farias", "Marcelo Pinto", "Murilo Cardoso",
        "Pedro Lucas Dias", "Ricardo Azevedo", "Sérgio Campos", "Tiago Moura", "Victor Hugo Leal",
        "Enzo Correia", "Arthur Siqueira", "Miguel Rezende", "Davi Macedo", "Bernardo Porto"
    ];
    private static readonly (string Name, int Minutes, decimal Price)[] Services =
    [
        ("Corte masculino", 40, 45m), ("Barba", 30, 35m), ("Corte + barba", 60, 70m),
        ("Corte infantil", 30, 40m), ("Pigmentação de barba", 45, 60m), ("Acabamento (pezinho)", 15, 15m),
        ("Sobrancelha", 15, 20m), ("Hidratação + corte", 60, 75m)
    ];
    private static readonly string[] Methods = ["Pix", "Pix", "Pix", "Credito", "Debito", "Dinheiro"];
    private static readonly (int Index, int Day, string Category, string Description)[] MonthlyExpenses =
    [
        (1, 5, "Aluguel", "Aluguel do espaço"), (2, 10, "Internet", "Internet e telefone"),
        (3, 15, "Material", "Lâminas, pomadas e produtos"), (4, 22, "Equipamento", "Manutenção das máquinas")
    ];

    public async Task<PresentationDemoResult> RunAsync(string email, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var account = await users.FindByEmailAsync(email.Trim())
            ?? throw new PresentationDemoRefusedException("Nenhuma conta com esse e-mail.");
        var owner = account.Id;
        if (!account.AccessEnabled || account.PendingSignup || account.PendingInvitation || !account.EmailConfirmed)
            throw new PresentationDemoRefusedException("A conta precisa estar ativa e com o e-mail confirmado.");
        if (account.CanManageUsers)
            throw new PresentationDemoRefusedException("A massa de demonstração não vai para a conta do administrador.");
        // Marca positiva: o plano pago vigente precisa ter sido liberado como cortesia de demonstração. Assim um
        // e-mail digitado errado não preenche a conta de um cliente pagante.
        if (!await db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.PersonalOwnerId == owner && x.AnnulmentId == null &&
                x.StartsAtUtc <= now && x.EndsAtUtc > now && EF.Functions.ILike(x.EvidenceReference, "%" + DemoMarker + "%"), ct))
            throw new PresentationDemoRefusedException(
                $"Libere o plano pago da conta demo com a referência contendo \"{DemoMarker}\" antes de gerar a massa.");
        await RefuseForeignDataAsync(owner, ct);

        var customers = await EnsureCustomersAsync(owner, ct);
        var services = await EnsureServicesAsync(owner, ct);
        await EnsureProfileAsync(owner, now, ct);

        var today = DateOnly.FromDateTime(agendaClock.LocalNow);
        await FinishStaleAsync(owner, now, ct);
        await EnsureHistoryAsync(owner, today, customers, services, ct);
        await EnsureReceiptsAsync(owner, today, customers, ct);
        await EnsureExpensesAsync(owner, today, now, ct);
        await EnsureBlocksAsync(owner, today, now, ct);
        await EnsureFutureAsync(owner, today, now, customers, services, ct);

        var all = db.ContextBookings.AsNoTracking().Where(x => x.PersonalOwnerId == owner);
        return new(customers.Length, services.Length,
            await all.CountAsync(x => x.Date < today, ct),
            await all.CountAsync(x => x.Status == ContextBookingStatus.Agendado && x.StartsAtUtc > now, ct),
            await db.Set<ManualBookingReceipt>().CountAsync(x => x.PersonalOwnerId == owner, ct),
            await db.Set<PersonalExpense>().CountAsync(x => x.PersonalOwnerId == owner, ct));
    }

    /// <summary>Só a própria massa pode existir na conta: qualquer dado de outra origem impede o comando.</summary>
    private async Task RefuseForeignDataAsync(Guid owner, CancellationToken ct)
    {
        var serviceNames = Services.Select(x => x.Name).ToArray();
        var expenseIds = Enumerable.Range(0, 36).SelectMany(back =>
        {
            var month = DateOnly.FromDateTime(agendaClock.LocalNow).AddMonths(1 - back);
            return MonthlyExpenses.Select(x => SeedId(owner, "despesa", month.Year * 1000 + month.Month * 10 + x.Index));
        }).ToArray();
        if (await db.ContextCustomers.AnyAsync(x => x.PersonalOwnerId == owner && !x.Email.EndsWith(CustomerEmailDomain), ct) ||
            await db.ContextServices.AnyAsync(x => x.PersonalOwnerId == owner && !serviceNames.Contains(x.Name), ct) ||
            await db.Set<PersonalExpense>().AnyAsync(x => x.PersonalOwnerId == owner && !expenseIds.Contains(x.Id), ct))
            throw new PresentationDemoRefusedException(
                "A conta já tem clientes, serviços ou despesas que não são da demonstração; nada foi alterado.");
    }

    private async Task<(Guid Id, string Name)[]> EnsureCustomersAsync(Guid owner, CancellationToken ct)
    {
        var result = new List<(Guid, string)>();
        for (var index = 0; index < CustomerNames.Length; index++)
        {
            var email = $"cliente{index + 1:00}{CustomerEmailDomain}";
            var existing = await db.ContextCustomers.AsNoTracking()
                .Where(x => x.PersonalOwnerId == owner && x.Email == email).Select(x => x.Id).FirstOrDefaultAsync(ct);
            if (existing == Guid.Empty)
            {
                existing = (await customerService.PersonalCreateAsync(owner, new CreateContextCustomerInput(
                    CustomerNames[index], email, $"1100000{index + 1:0000}"), ct)).Id;
                db.ChangeTracker.Clear();
            }
            result.Add((existing, CustomerNames[index]));
        }
        return [.. result];
    }

    private async Task<(Guid Id, string Name, int Minutes, decimal Price)[]> EnsureServicesAsync(Guid owner, CancellationToken ct)
    {
        var result = new List<(Guid, string, int, decimal)>();
        foreach (var (name, minutes, price) in Services)
        {
            var existing = await db.ContextServices.AsNoTracking()
                .Where(x => x.PersonalOwnerId == owner && x.Name == name).OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
            var id = existing?.Id ?? (await serviceService.PersonalCreateAsync(owner,
                new CreateContextServiceInput(name, minutes, price), ct)).Id;
            db.ChangeTracker.Clear();
            result.Add((id, name, existing?.DurationMinutes ?? minutes, existing?.Price ?? price));
        }
        return [.. result];
    }

    private async Task EnsureProfileAsync(Guid owner, DateTime now, CancellationToken ct)
    {
        var profile = await db.Set<ProfessionalProfile>().SingleOrDefaultAsync(x => x.UserId == owner, ct);
        if (profile is null)
            db.Set<ProfessionalProfile>().Add(new ProfessionalProfile { UserId = owner, Profession = "Barbeiro", UpdatedAtUtc = now });
        else if (string.IsNullOrWhiteSpace(profile.Profession))
        {
            profile.Profession = "Barbeiro";
            profile.UpdatedAtUtc = now;
        }
        if (!await db.Set<ProfessionalPaymentSettings>().AnyAsync(x => x.UserId == owner, ct))
            db.Set<ProfessionalPaymentSettings>().Add(new ProfessionalPaymentSettings
            { UserId = owner, PixKey = "pix.barbearia@demo.atendaly.invalid", UpdatedAtUtc = now });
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
        db.ChangeTracker.Clear();
    }

    private static int Hash(DateOnly date, int slot) => (int)(((long)date.DayNumber * 7919 + slot * 104729L) % 1000);

    private static bool WorkingDay(DateOnly date) => date.DayOfWeek is >= DayOfWeek.Tuesday and <= DayOfWeek.Saturday;

    // Metade dos atendimentos vai para 12 clientes fiéis, como numa barbearia de bairro.
    private static int Customer(int hash, int count) => hash % 100 < 50 ? hash % 12 : hash % count;

    private static int Service(int hash, int slot, int count) => (hash / 7 + slot) % count;

    /// <summary>Atendimentos que eram futuros numa execução anterior e já passaram recebem um resultado.</summary>
    private async Task FinishStaleAsync(Guid owner, DateTime now, CancellationToken ct)
    {
        var stale = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == owner && x.Status == ContextBookingStatus.Agendado && x.EndsAtUtc < now)
            .Select(x => new { x.Id, x.Date, x.StartTime }).ToListAsync(ct);
        foreach (var booking in stale)
        {
            var slot = Array.IndexOf(Slots, booking.StartTime);
            var status = Hash(booking.Date, slot) % 17 == 0 ? ContextBookingStatus.NaoCompareceu : ContextBookingStatus.Concluido;
            try { await bookings.PersonalFinishAsync(owner, booking.Id, status, ct); }
            catch (BusinessException) { }
            db.ChangeTracker.Clear();
        }
    }

    private async Task EnsureHistoryAsync(Guid owner, DateOnly today, (Guid Id, string Name)[] customers,
        (Guid Id, string Name, int Minutes, decimal Price)[] services, CancellationToken ct)
    {
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-HistoryMonths);
        var taken = (await db.ContextBookings.AsNoTracking()
                .Where(x => x.PersonalOwnerId == owner && x.Date >= first && x.Date < today)
                .Select(x => new { x.Date, x.StartTime, x.EndTime }).ToListAsync(ct))
            .Select(x => (x.Date, x.StartTime, x.EndTime)).ToList();
        // Bloqueios também ocupam a agenda: o histórico nunca cai em cima de um curso ou manutenção.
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
                // Movimento cresce ao longo dos meses e o sábado é o dia mais cheio.
                var growth = (date.DayNumber - first.DayNumber) * 120 / Math.Max(1, today.DayNumber - first.DayNumber);
                var busy = (date.DayOfWeek == DayOfWeek.Saturday ? 780 : 560) + growth;
                for (var slot = 0; slot < Slots.Length; slot++)
                {
                    var hash = Hash(date, slot);
                    var start = Slots[slot];
                    var service = services[Service(hash, slot, services.Length)];
                    var end = start.AddMinutes(service.Minutes);
                    if (hash >= busy || taken.Any(x => x.Date == date && x.StartTime < end && x.EndTime > start)) continue;
                    var customer = customers[Customer(hash, customers.Length)];
                    var status = hash % 17 == 0 ? ContextBookingStatus.NaoCompareceu :
                        hash % 19 == 0 ? ContextBookingStatus.Cancelado : ContextBookingStatus.Concluido;
                    var startsAt = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(start), agendaClock.Zone);
                    var booking = new ContextBooking
                    {
                        Id = SeedId(owner, "atendimento", date.DayNumber * 10 + slot),
                        PersonalOwnerId = owner,
                        ProfessionalId = owner,
                        CustomerId = customer.Id,
                        IdentityCustomerId = customer.Id,
                        ServiceId = service.Id,
                        ServiceName = service.Name,
                        DurationMinutes = service.Minutes,
                        Price = service.Price,
                        Date = date,
                        StartTime = start,
                        EndTime = end,
                        StartsAtUtc = startsAt,
                        EndsAtUtc = startsAt.AddMinutes(service.Minutes),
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

    private async Task EnsureReceiptsAsync(Guid owner, DateOnly today, (Guid Id, string Name)[] customers, CancellationToken ct)
    {
        var stamp = await db.Users.AsNoTracking().Where(x => x.Id == owner).Select(x => x.SecurityStamp).SingleAsync(ct);
        var credential = new PersonalExportCredential(owner, stamp ?? "", false, null, null);
        var pending = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == owner && x.Status == ContextBookingStatus.Concluido &&
                !db.Set<ManualBookingReceipt>().Any(r => r.BookingId == x.Id))
            .OrderBy(x => x.StartsAtUtc).ToListAsync(ct);
        foreach (var booking in pending)
        {
            var slot = Math.Max(0, Array.IndexOf(Slots, booking.StartTime));
            var hash = Hash(booking.Date, slot);
            // Parte dos atendimentos recentes fica sem pagamento, para a lista "A receber" ter o que cobrar.
            if (hash % 25 == 0 || (today.DayNumber - booking.Date.DayNumber <= 4 && hash % 3 == 0)) continue;
            var customer = customers.FirstOrDefault(x => x.Id == booking.CustomerId);
            if (customer.Id == Guid.Empty) continue;
            var command = SeedId(owner, "recebimento", booking.Date.DayNumber * 10 + slot);
            try
            {
                await receipts.ConfirmAsync(credential, booking.Id, new ConfirmManualBookingReceiptInput(command,
                    "Personal", owner, checked((long)(booking.Price * 100m)), customer.Id, customer.Name,
                    booking.ServiceId, booking.ServiceName, Methods[hash % Methods.Length],
                    hash % 23 == 0 ? 1000 : 0), ct);
            }
            catch (BusinessException) { db.ChangeTracker.Clear(); continue; }
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"ManualBookingReceipts\" SET \"ConfirmedAtUtc\" = {booking.EndsAtUtc.AddMinutes(5 + hash % 50)} WHERE \"CommandId\" = {command} AND \"PersonalOwnerId\" = {owner}", ct);
            db.ChangeTracker.Clear();
        }
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    private async Task EnsureExpensesAsync(Guid owner, DateOnly today, DateTime now, CancellationToken ct)
    {
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-HistoryMonths);
        for (var month = first; month <= today; month = month.AddMonths(1))
        {
            var key = month.Year * 1000 + month.Month * 10;
            var variable = (int)((long)key * 2654435761L % 120);
            foreach (var (index, day, category, description) in MonthlyExpenses)
            {
                var id = SeedId(owner, "despesa", key + index);
                var date = new DateOnly(month.Year, month.Month, Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
                // Despesa futura nasce agora, como no app; senão pagá-la antes da data violaria a ordem criação → pagamento.
                var createdAt = Min(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(11, 0)), agendaClock.Zone), now);
                if (!await db.Set<PersonalExpense>().AnyAsync(x => x.Id == id, ct))
                {
                    var cents = index switch { 1 => 120000L, 2 => 9990L, 3 => 18000L + variable * 100, _ => 6000L + variable * 40 };
                    db.Set<PersonalExpense>().Add(new PersonalExpense
                    {
                        Id = id,
                        CommandId = SeedId(owner, "despesa-comando", key + index),
                        PersonalOwnerId = owner,
                        CreatedById = owner,
                        AmountCents = cents,
                        OccurrenceDate = date,
                        Category = category,
                        Description = description,
                        CreatedAtUtc = createdAt
                    });
                }
                else if (await db.Set<PersonalExpensePayment>().AnyAsync(x => x.ExpenseId == id, ct)) continue;
                else createdAt = await db.Set<PersonalExpense>().Where(x => x.Id == id).Select(x => x.CreatedAtUtc).SingleAsync(ct);
                if (date <= today)
                    db.Set<PersonalExpensePayment>().Add(new PersonalExpensePayment
                    {
                        Id = SeedId(owner, "pagamento-despesa", key + index),
                        CommandId = SeedId(owner, "pagamento-despesa-comando", key + index),
                        ExpenseId = id,
                        PersonalOwnerId = owner,
                        PaidById = owner,
                        PaidAtUtc = Max(createdAt, Min(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(11, 0)), agendaClock.Zone), now)),
                        PaidOn = date
                    });
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    private async Task EnsureBlocksAsync(Guid owner, DateOnly today, DateTime now, CancellationToken ct)
    {
        foreach (var (offset, start, end, reason) in new[]
        {
            (5, new TimeOnly(14, 0), new TimeOnly(17, 0), "Curso de visagismo"),
            (12, new TimeOnly(9, 0), new TimeOnly(12, 0), "Manutenção das máquinas")
        })
        {
            var date = today.AddDays(offset);
            while (!WorkingDay(date)) date = date.AddDays(1);
            var startsAt = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(start), agendaClock.Zone);
            var endsAt = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(end), agendaClock.Zone);
            if (await db.Set<PersonalTimeBlock>().AnyAsync(x => x.OwnerId == owner && x.StartsAtUtc < endsAt && x.EndsAtUtc > startsAt, ct) ||
                await db.ContextBookings.AnyAsync(x => x.ProfessionalId == owner && x.Status != ContextBookingStatus.Cancelado &&
                    x.StartsAtUtc < endsAt && x.EndsAtUtc > startsAt, ct))
                continue;
            db.Set<PersonalTimeBlock>().Add(new PersonalTimeBlock
            {
                Id = SeedId(owner, "bloqueio", date.DayNumber * 100 + start.Hour),
                OwnerId = owner,
                Date = date,
                StartTime = start,
                EndTime = end,
                StartsAtUtc = startsAt,
                EndsAtUtc = endsAt,
                Reason = reason,
                CreatedAtUtc = now
            });
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    private async Task EnsureFutureAsync(Guid owner, DateOnly today, DateTime now, (Guid Id, string Name)[] customers,
        (Guid Id, string Name, int Minutes, decimal Price)[] services, CancellationToken ct)
    {
        for (var offset = 0; offset <= FutureDays; offset++)
        {
            var date = today.AddDays(offset);
            if (!WorkingDay(date)) continue;
            var busy = offset <= 7 ? 780 : offset <= 14 ? 520 : 300;
            for (var slot = 0; slot < Slots.Length; slot++)
            {
                var hash = Hash(date, slot);
                var start = Slots[slot];
                if (hash >= busy || TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(start), agendaClock.Zone) <= now.AddMinutes(30))
                    continue;
                try
                {
                    // A própria agenda recusa conflito com bloqueio ou outro atendimento.
                    var created = await bookings.PersonalCreateAsync(owner, new CreateContextBookingInput(
                        customers[Customer(hash, customers.Length)].Id,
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

    private static Guid SeedId(Guid owner, string kind, int index)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"atendaly-demo:{owner:N}:{kind}:{index}"))[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }
}
