using System.Text;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Configuration;

public sealed class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
}
public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options) =>
        !string.IsNullOrWhiteSpace(options.Key) && Encoding.UTF8.GetByteCount(options.Key) >= 32 &&
        !options.Key.StartsWith("SUBSTITUA", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(options.Issuer) && !string.IsNullOrWhiteSpace(options.Audience)
            ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail("Configure Jwt:Key (mínimo 32 bytes), Jwt:Issuer e Jwt:Audience; não use placeholders.");
}
