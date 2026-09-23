using Agendamentos.Api.Configuration;

namespace Agendamentos.UnitTests;

public sealed class AgendaOptionsTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Fuso/Inexistente")]
    [InlineData("E. South America Standard Time")]
    public void RejectsMissingUnknownOrWindowsTimeZone(string zone)
    {
        var result = new AgendaOptionsValidator().Validate(null, new AgendaOptions { TimeZoneId = zone });
        Assert.False(result.Succeeded);
    }

    [Theory]
    [InlineData("America/Fortaleza")]
    [InlineData("Etc/UTC")]
    public void AcceptsExplicitIanaTimeZone(string zone)
    {
        var result = new AgendaOptionsValidator().Validate(null, new AgendaOptions { TimeZoneId = zone });
        Assert.True(result.Succeeded);
    }
}
