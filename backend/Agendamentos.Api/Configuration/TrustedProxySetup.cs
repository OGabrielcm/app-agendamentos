using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Configuration;

public sealed class TrustedProxyOptions
{
    public bool Enabled { get; set; }
    public string[] Addresses { get; set; } = [];
    /// <summary>
    /// Usa o X-Real-IP que a borda do Railway define com o IP do cliente. Só serve quando o app recebe tráfego
    /// exclusivamente pela borda do Railway (DNS da Cloudflare sem proxy), como na produção.
    /// </summary>
    public bool RailwayEdge { get; set; }
}

public sealed class TrustedProxyOptionsValidator : IValidateOptions<TrustedProxyOptions>
{
    public ValidateOptionsResult Validate(string? name, TrustedProxyOptions options) =>
        options.Addresses.Any(x => !IPAddress.TryParse(x, out _)) || options.Enabled && options.Addresses.Length == 0
            || options.Enabled && options.RailwayEdge
            ? ValidateOptionsResult.Fail("Configure endereços IP explícitos para os proxies confiáveis ou use só a borda do Railway.")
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

    public static IApplicationBuilder UseRailwayEdgeClientAddress(this IApplicationBuilder app)
    {
        if (!app.ApplicationServices.GetRequiredService<IOptions<TrustedProxyOptions>>().Value.RailwayEdge) return app;
        return app.Use(async (context, next) =>
        {
            if (ClientAddress(context.Request.Headers["X-Real-IP"]) is IPAddress address)
                context.Connection.RemoteIpAddress = address;
            await next(context);
        });
    }

    public static IPAddress? ClientAddress(string? header) =>
        header is { Length: > 0 and <= 64 } && !header.Contains(',') && IPAddress.TryParse(header.Trim(), out var address)
            ? address : null;
}
