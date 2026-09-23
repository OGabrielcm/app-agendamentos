using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Configuration;

public sealed class AgendaOptions
{
    public const string SectionName = "Agenda";
    public string TimeZoneId { get; set; } = string.Empty;
}

public sealed class AgendaOptionsValidator : IValidateOptions<AgendaOptions>
{
    public ValidateOptionsResult Validate(string? name, AgendaOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.TimeZoneId) ||
            !TimeZoneInfo.TryConvertIanaIdToWindowsId(options.TimeZoneId, out _) ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZoneId, out _))
        {
            return ValidateOptionsResult.Fail("Agenda:TimeZoneId deve ser um identificador IANA válido da unidade.");
        }
        return ValidateOptionsResult.Success;
    }
}
