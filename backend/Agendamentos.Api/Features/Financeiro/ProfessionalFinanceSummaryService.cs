using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Finance;

public sealed record FinanceAmountDto(long Cents, int Count);
public sealed record FinanceMethodDto(string Method, long Cents, int Count);
public sealed record FinanceDayDto(DateOnly Date, long Cents);
public sealed record FinanceItemDto(Guid BookingId, DateOnly Date, string StartTime, Guid CustomerId,
    string CustomerName, string CustomerMobile, string ServiceName, string Status, long? PriceCents,
    string? PaymentMethod, long DiscountCents, long? AmountCents, DateTime? PaidAtUtc);
public sealed record FinanceSummaryDto(DateOnly From, DateOnly To, string TimeZoneId, FinanceAmountDto Received,
    FinanceAmountDto Receivable, FinanceAmountDto Scheduled, FinanceAmountDto Missed,
    IReadOnlyList<FinanceMethodDto> ByMethod, IReadOnlyList<FinanceDayDto> ByDay,
    IReadOnlyList<FinanceItemDto> Receivables, IReadOnlyList<FinanceItemDto> Movements);

public sealed class ProfessionalFinanceSummaryService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock,
    IOptions<AgendaOptions> options)
{
    private static readonly string[] Methods = ["Pix", "Credito", "Debito", "Dinheiro", "NaoInformado"];
    private static readonly DateOnly FirstDate = new(2000, 1, 1);
    private static readonly DateOnly LastDate = new(2099, 12, 31);

    public async Task<FinanceSummaryDto> SummaryAsync(PersonalExportCredential credential, DateOnly? from,
        DateOnly? to, CancellationToken ct)
    {
        if (from is not DateOnly start || to is not DateOnly end || end < start || start < FirstDate || end > LastDate)
            throw BusinessException.Invalid();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(start.ToDateTime(TimeOnly.MinValue), zone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(end.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
        var actor = credential.Actor;
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await credential.VerifyAsync(db, clock, ct);
        await PlanEntitlementPolicy.EnsurePersonalFinanceAsync(db, credential.Actor, clock.GetUtcNow().UtcDateTime, ct);
        var receipts = db.Set<ManualBookingReceipt>().AsNoTracking()
            .Where(x => x.ReceiverKind == ManualReceiptReceiverKind.Personal && x.PersonalOwnerId == actor);
        var rows = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor && x.CompanyId == null && x.Status != ContextBookingStatus.Cancelado &&
                (x.Date >= start && x.Date <= end ||
                 x.Status == ContextBookingStatus.Concluido && !receipts.Any(r => r.BookingId == x.Id) ||
                 receipts.Any(r => r.BookingId == x.Id && r.ConfirmedAtUtc >= startUtc && r.ConfirmedAtUtc < endUtc)))
            .Select(x => new
            {
                x.Id,
                x.Date,
                x.StartTime,
                x.Status,
                CustomerId = x.IdentityCustomerId,
                CustomerName = x.IdentityCustomer.Name,
                CustomerMobile = x.IdentityCustomer.Mobile,
                x.ServiceName,
                Price = db.Set<BookingFinancialSnapshot>().Where(s => s.BookingId == x.Id)
                    .Select(s => (long?)s.PriceCents).FirstOrDefault(),
                Receipt = receipts.Where(r => r.BookingId == x.Id)
                    .Select(r => new { r.PaymentMethod, r.PriceCents, r.DiscountCents, r.ConfirmedAtUtc })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);
        await transaction.CommitAsync(ct);

        var items = rows.Select(x =>
        {
            var status = x.Status switch
            {
                ContextBookingStatus.Agendado => "Agendado",
                ContextBookingStatus.NaoCompareceu => "Faltou",
                _ => x.Receipt is null ? "AReceber" : "Pago"
            };
            var price = x.Receipt?.PriceCents ?? x.Price;
            return new FinanceItemDto(x.Id, x.Date, x.StartTime.ToString("HH:mm"), x.CustomerId, x.CustomerName,
                x.CustomerMobile, x.ServiceName, status, price,
                x.Receipt is null ? null : x.Receipt.PaymentMethod?.ToString() ?? "NaoInformado",
                x.Receipt?.DiscountCents ?? 0, price is long cents ? cents - (x.Receipt?.DiscountCents ?? 0) : null,
                x.Receipt?.ConfirmedAtUtc);
        }).ToList();

        var paid = items.Where(x => x.PaidAtUtc is DateTime at && at >= startUtc && at < endUtc).ToList();
        var receivable = items.Where(x => x.Status == "AReceber").OrderBy(x => x.Date).ThenBy(x => x.StartTime).ToList();
        var inRange = items.Where(x => x.Date >= start && x.Date <= end).ToList();
        DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
        var paidByDay = paid.GroupBy(x => LocalDay(x.PaidAtUtc!.Value))
            .ToDictionary(x => x.Key, x => x.Sum(item => item.AmountCents ?? 0));

        return new(start, end, options.Value.TimeZoneId,
            Sum(paid),
            Sum(receivable),
            Sum(inRange.Where(x => x.Status == "Agendado")),
            Sum(inRange.Where(x => x.Status == "Faltou")),
            Methods.Select(method =>
            {
                var group = paid.Where(x => x.PaymentMethod == method).ToList();
                return new FinanceMethodDto(method, group.Sum(x => x.AmountCents ?? 0), group.Count);
            }).ToList(),
            Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(offset =>
            {
                var day = start.AddDays(offset);
                return new FinanceDayDto(day, paidByDay.GetValueOrDefault(day));
            }).ToList(),
            receivable,
            items.Where(x => x.Status == "AReceber" || x.Date >= start && x.Date <= end ||
                    x.PaidAtUtc is DateTime at && at >= startUtc && at < endUtc)
                .OrderByDescending(x => x.Date).ThenByDescending(x => x.StartTime).ToList());
    }

    private static FinanceAmountDto Sum(IEnumerable<FinanceItemDto> items)
    {
        var list = items.ToList();
        return new(list.Sum(x => x.AmountCents ?? 0), list.Count);
    }
}
