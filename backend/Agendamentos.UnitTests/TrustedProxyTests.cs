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
}
