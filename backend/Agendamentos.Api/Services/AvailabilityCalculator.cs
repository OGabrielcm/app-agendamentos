using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.Services;

public static class AvailabilityCalculator
{
    public static IReadOnlyList<SlotDto> Calculate(DateOnly date, TimeOnly open, TimeOnly close, int duration,
        DateTime nowLocal, TimeZoneInfo zone, IReadOnlyList<SlotDto> busy)
    {
        ValidateDuration(duration);
        var result = new List<SlotDto>();
        var step = duration * TimeSpan.TicksPerMinute;
        // Aritmética em ticks evita o wrap de TimeOnly.AddMinutes à meia-noite.
        for (var ticks = open.Ticks; ticks + step <= close.Ticks; ticks += step)
        {
            var slot = Candidate(date, new TimeOnly(ticks), open, close, duration, nowLocal, zone);
            if (slot is not null && !busy.Any(other => Overlaps(slot, other))) result.Add(slot);
        }
        return result;
    }
    public static SlotDto? Candidate(DateOnly date, TimeOnly start, TimeOnly open, TimeOnly close, int duration,
        DateTime nowLocal, TimeZoneInfo zone)
    {
        ValidateDuration(duration);
        var step = duration * TimeSpan.TicksPerMinute;
        var endTicks = start.Ticks + step;
        if (start.Ticks % TimeSpan.TicksPerMinute != 0 || open >= close || start < open ||
            endTicks > close.Ticks || endTicks >= TimeSpan.TicksPerDay || (start.Ticks - open.Ticks) % step != 0) return null;
        var end = new TimeOnly(endTicks);
        var begins = date.ToDateTime(start, DateTimeKind.Unspecified);
        var ends = date.ToDateTime(end, DateTimeKind.Unspecified);
        if (begins <= nowLocal || zone.IsInvalidTime(begins) || zone.IsInvalidTime(ends) ||
            zone.IsAmbiguousTime(begins) || zone.IsAmbiguousTime(ends)) return null;
        return new(start, end);
    }
    public static bool Overlaps(SlotDto first, SlotDto second) => first.HoraInicio < second.HoraFim && second.HoraInicio < first.HoraFim;
    private static void ValidateDuration(int duration)
    {
        if (duration is < 1 or > 1439) throw new ArgumentOutOfRangeException(nameof(duration));
    }
}
