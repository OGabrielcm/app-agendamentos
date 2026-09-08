using Agendamentos.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Services;

public sealed class AgendaClock(TimeProvider time, IOptions<AgendaOptions> options)
{
    public string ZoneId => options.Value.TimeZoneId;
    public DateTime LocalNow => TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById(ZoneId));
}
