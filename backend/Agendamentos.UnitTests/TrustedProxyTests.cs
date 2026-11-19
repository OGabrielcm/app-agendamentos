using System.Net;
using Agendamentos.Api.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Agendamentos.UnitTests;

public sealed class TrustedProxyTests
{
    [Theory]
    [InlineData(false, "127.0.0.1", "127.0.0.1", "http")]
    [InlineData(true, "192.0.2.10", "192.0.2.10", "http")]
    [InlineData(true, "127.0.0.1", "198.51.100.7", "https")]
    public async Task ForwardingAcceptsOnlyAnExplicitlyTrustedPeer(bool enabled, string peer, string expected, string scheme)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TrustedProxies:Enabled"] = enabled.ToString(),
            ["TrustedProxies:Addresses:0"] = "127.0.0.1"
        }).Build();
        using var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuration)
            .AddTrustedProxies().BuildServiceProvider();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = "198.51.100.7";
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask,
            services.GetRequiredService<ILoggerFactory>(), services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());
        await middleware.Invoke(context);
        Assert.Equal(expected, context.Connection.RemoteIpAddress!.ToString());
        Assert.Equal(scheme, context.Request.Scheme);
    }

    [Fact]
    public void ForwardingRequiresValidExplicitAddresses()
    {
        var validator = new TrustedProxyOptionsValidator();
        Assert.True(validator.Validate(null, new()).Succeeded);
        Assert.True(validator.Validate(null, new() { Enabled = true }).Failed);
        Assert.True(validator.Validate(null, new() { Enabled = true, Addresses = ["0.0.0.0/0"] }).Failed);
        Assert.True(validator.Validate(null, new() { Enabled = true, Addresses = ["proxy.invalid"] }).Failed);
        Assert.True(validator.Validate(null, new() { Enabled = true, Addresses = ["127.0.0.1", "::1"] }).Succeeded);
    }

    [Theory]
    [InlineData(true, "198.51.100.7", "198.51.100.7")]
    [InlineData(true, "2001:db8::7", "2001:db8::7")]
    [InlineData(true, "198.51.100.7, 10.0.0.1", "10.1.2.3")]
    [InlineData(true, "não é ip", "10.1.2.3")]
    [InlineData(false, "198.51.100.7", "10.1.2.3")]
    public async Task Railway_edge_client_address_comes_from_x_real_ip_only_when_enabled(bool enabled, string header, string expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TrustedProxies:RailwayEdge"] = enabled.ToString()
        }).Build();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuration)
            .AddTrustedProxies().BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        string? seen = null;
        app.UseRailwayEdgeClientAddress();
        app.Run(context => { seen = context.Connection.RemoteIpAddress?.ToString(); return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.1.2.3");
        context.Request.Headers["X-Real-IP"] = header;
        await app.Build()(context);
        Assert.Equal(expected, seen);
    }

    [Fact]
    public void Railway_edge_cannot_be_combined_with_explicit_forwarding()
    {
        var validator = new TrustedProxyOptionsValidator();
        Assert.True(validator.Validate(null, new() { RailwayEdge = true }).Succeeded);
        Assert.True(validator.Validate(null, new() { Enabled = true, Addresses = ["127.0.0.1"], RailwayEdge = true }).Failed);
    }
}
