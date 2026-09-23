using Agendamentos.Api.Configuration;

namespace Agendamentos.UnitTests;

public sealed class JwtOptionsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("short-key")]
    [InlineData("SUBSTITUA_POR_SEGREDO_ALEATORIO_DE_PELO_MENOS_32_BYTES")]
    public void RejectsWeakOrPlaceholderKeys(string key)
    {
        Assert.False(new JwtOptionsValidator().Validate(null, new() { Key = key, Issuer = "issuer", Audience = "audience" }).Succeeded);
    }
    [Theory]
    [InlineData("", "audience")]
    [InlineData("issuer", "")]
    public void RequiresIssuerAndAudience(string issuer, string audience)
    {
        Assert.False(new JwtOptionsValidator().Validate(null, new() { Key = new string('x', 64), Issuer = issuer, Audience = audience }).Succeeded);
    }
}
