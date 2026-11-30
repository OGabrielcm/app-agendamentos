using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Seed;

internal sealed record PersonalDemoAgendaOptions(
    TimeOnly[] Slots,
    int LoyalCustomerPercent,
    string[] PaymentMethods,
    int UnpaidRecentDays,
    Func<Guid, int, Guid> ReceiptCommandId,
    (int Offset, TimeOnly Start, TimeOnly End, string Reason)[] Blocks,
    Func<Guid, DateOnly, TimeOnly, Guid> BlockId);

internal sealed class PersonalDemoAgenda(AppDbContext db, AgendaClock agendaClock, ContextBookingService bookings,
    ManualBookingReceiptService receipts, PersonalDemoAgendaOptions options, Guid owner)
{
    public static int Hash(DateOnly date, int slot) => (int)(((long)date.DayNumber * 7919 + slot * 104729L) % 1000);

    public static bool WorkingDay(DateOnly date) => date.DayOfWeek is >= DayOfWeek.Tuesday and <= DayOfWeek.Saturday;

    public static int Service(int hash, int slot, int count) => (hash / 7 + slot) % count;

    public int Customer(int hash, int count) => hash % 100 < options.LoyalCustomerPercent ? hash % 12 : hash % count;

    public static int MinuteOfDay(TimeOnly time) => time.Hour * 60 + time.Minute;

    private int SlotKey(TimeOnly start)
    {
        var slot = Array.IndexOf(options.Slots, start);
        return slot >= 0 ? slot : options.Slots.Length + MinuteOfDay(start);
    }

    /// <summary>Atendimentos que eram futuros numa execução anterior e já passaram recebem um resultado.</summary>
    public async Task FinishStaleAsync(DateTime now, CancellationToken ct)
    {
        var stale = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == owner && x.Status == ContextBookingStatus.Agendado && x.EndsAtUtc < now)
            .Select(x => new { x.Id, x.Date, x.StartTime }).ToListAsync(ct);
        foreach (var booking in stale)
        {
            var status = Hash(booking.Date, SlotKey(booking.StartTime)) % 17 == 0 ? ContextBookingStatus.NaoCompareceu : ContextBookingStatus.Concluido;
            try { await bookings.PersonalFinishAsync(owner, booking.Id, status, ct); }
            catch (BusinessException) { }
            db.ChangeTracker.Clear();
        }
    }

    public async Task EnsureReceiptsAsync(DateOnly today, DateTime now, IReadOnlyList<(Guid Id, string Name)> customers,
        CancellationToken ct)
    {
        var stamp = await db.Users.AsNoTracking().Where(x => x.Id == owner).Select(x => x.SecurityStamp).SingleAsync(ct);
        var credential = new PersonalExportCredential(owner, stamp ?? "", false, null, null);
        var pending = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == owner && x.Status == ContextBookingStatus.Concluido &&
                !db.Set<ManualBookingReceipt>().Any(r => r.BookingId == x.Id))
            .OrderBy(x => x.StartsAtUtc).ToListAsync(ct);
        var commandHolders = await db.Set<ManualBookingReceipt>().AsNoTracking().Where(x => x.ActorId == owner)
            .ToDictionaryAsync(x => x.CommandId, x => x.BookingId, ct);
        foreach (var booking in pending)
        {
            var slot = SlotKey(booking.StartTime);
            var hash = Hash(booking.Date, slot);
            // Parte dos atendimentos recentes fica sem pagamento, para a lista "A receber" ter o que cobrar.
            if (hash % 25 == 0 || (today.DayNumber - booking.Date.DayNumber <= options.UnpaidRecentDays && hash % 3 == 0)) continue;
            var customer = customers.FirstOrDefault(x => x.Id == booking.CustomerId);
            if (customer.Id == Guid.Empty) continue;
            var minuteCommand = options.ReceiptCommandId(owner, checked(booking.Date.DayNumber * 1440 + MinuteOfDay(booking.StartTime)));
            var command = slot < options.Slots.Length
                ? options.ReceiptCommandId(owner, booking.Date.DayNumber * 10 + slot)
                : minuteCommand;
            if (commandHolders.TryGetValue(command, out var holder) && holder != booking.Id) command = minuteCommand;
            try
            {
                await receipts.ConfirmAsync(credential, booking.Id, new ConfirmManualBookingReceiptInput(command,
                    "Personal", owner, checked((long)(booking.Price * 100m)), customer.Id, customer.Name,
                    booking.ServiceId, booking.ServiceName, options.PaymentMethods[hash % options.PaymentMethods.Length],
                    hash % 23 == 0 ? 1000 : 0), ct);
            }
            catch (BusinessException) { db.ChangeTracker.Clear(); continue; }
            var confirmedAt = booking.EndsAtUtc.AddMinutes(5 + hash % 50);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"ManualBookingReceipts\" SET \"ConfirmedAtUtc\" = {(confirmedAt < now ? confirmedAt : now)} WHERE \"CommandId\" = {command} AND \"PersonalOwnerId\" = {owner}", ct);
            db.ChangeTracker.Clear();
        }
    }

    public async Task EnsureBlocksAsync(DateOnly today, DateTime now, CancellationToken ct)
    {
        foreach (var (offset, start, end, reason) in options.Blocks)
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
                Id = options.BlockId(owner, date, start),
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
}
