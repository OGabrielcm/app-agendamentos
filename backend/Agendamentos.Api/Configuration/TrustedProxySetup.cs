using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Configuration;

public sealed class TrustedProxyOptions
{
    public bool Enabled { get; set; }
    public string[] Addresses { get; set; } = [];
}

public sealed class TrustedProxyOptionsValidator : IValidateOptions<TrustedProxyOptions>
{
    public ValidateOptionsResult Validate(string? name, TrustedProxyOptions options) =>
        options.Addresses.Any(x => !IPAddress.TryParse(x, out _)) || options.Enabled && options.Addresses.Length == 0
            ? ValidateOptionsResult.Fail("Configure endereços IP explícitos para os proxies confiáveis.")
            : ValidateOptionsResult.Success;
}

public static class TrustedProxySetup
{
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services)
    {
        services.AddOptions<TrustedProxyOptions>().BindConfiguration("TrustedProxies").ValidateOnStart();
        services.AddSingleton<IValidateOptions<TrustedProxyOptions>, TrustedProxyOptionsValidator>();
        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<TrustedProxyOptions>>((options, configured) =>
        {
            var proxies = configured.Value;
            options.ForwardedHeaders = proxies.Enabled
                ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto : ForwardedHeaders.None;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            if (proxies.Enabled)
                foreach (var address in proxies.Addresses) options.KnownProxies.Add(IPAddress.Parse(address));
        });
        return services;
    }
}
