using Agendamentos.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Services;

public sealed class AgendaClock(TimeProvider time, IOptions<AgendaOptions> options)
{
    public string ZoneId => options.Value.TimeZoneId;
    private TimeZoneInfo? zone;

    public TimeZoneInfo Zone => zone ??= TimeZoneInfo.FindSystemTimeZoneById(ZoneId);
    public DateTime LocalNow => TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, Zone);

    public DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone));

    public (DateTime StartUtc, DateTime EndUtc) DayRangeUtc(DateOnly from, DateOnly to) =>
        (TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), Zone),
            TimeZoneInfo.ConvertTimeToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), Zone));
}
