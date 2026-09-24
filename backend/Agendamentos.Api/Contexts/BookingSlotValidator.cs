using Agendamentos.Api.Services;

namespace Agendamentos.Api.Contexts;

public static class BookingSlotValidator
{
    public static (TimeOnly End, DateTime StartsAtUtc, DateTime EndsAtUtc) Validate(
        DateOnly date, TimeOnly start, int minutes, AgendaClock agendaClock)
    {
        if (minutes is < 1 or > 1439 || start.Ticks % TimeSpan.TicksPerMinute != 0 ||
            start.Ticks + minutes * TimeSpan.TicksPerMinute >= TimeSpan.TicksPerDay)
            throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha um horário válido no mesmo dia.");
        var end = new TimeOnly(start.Ticks + minutes * TimeSpan.TicksPerMinute);
        var localStart = date.ToDateTime(start, DateTimeKind.Unspecified);
        var localEnd = date.ToDateTime(end, DateTimeKind.Unspecified);
        var zone = agendaClock.Zone;
        if (localStart <= agendaClock.LocalNow || zone.IsInvalidTime(localStart) || zone.IsInvalidTime(localEnd) ||
            zone.IsAmbiguousTime(localStart) || zone.IsAmbiguousTime(localEnd))
            throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha um horário futuro válido no fuso da agenda.");
        return (end, TimeZoneInfo.ConvertTimeToUtc(localStart, zone), TimeZoneInfo.ConvertTimeToUtc(localEnd, zone));
    }
}
