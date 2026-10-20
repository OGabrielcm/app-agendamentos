using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.DTOs;

namespace Agendamentos.IntegrationTests;

public sealed class FrontendHostingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "agenda-frontend-" + Guid.NewGuid().ToString("N"));
    private readonly TestApi _api;
    private readonly HttpClient _client;

    public FrontendHostingTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        Directory.CreateDirectory(Path.Combine(_root, "api"));
        File.WriteAllText(Path.Combine(_root, "index.html"), "<!doctype html><title>Agenda synthetic frontend</title>");
        File.WriteAllText(Path.Combine(_root, "assets", "index-test123.js"), "export const synthetic = true;");
        File.WriteAllText(Path.Combine(_root, "api", "private.js"), "must not be served");
        _api = new TestApi("Host=127.0.0.1;Port=1;Database=synthetic;Username=test;Timeout=1", webRoot: _root);
        _client = _api.CreateClient();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/atendimento/synthetic")]
    public async Task Frontend_supports_navigation_without_caching_html(string path)
    {
        var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Agenda synthetic frontend", await response.Content.ReadAsStringAsync());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        var policy = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("connect-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
    }

    [Fact]
    public async Task Compiled_assets_are_cached_and_support_head()
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, "/assets/index-test123.js");
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(365), response.Headers.CacheControl?.MaxAge);
        Assert.Contains(response.Headers.CacheControl!.Extensions, value => value.Name == "immutable");
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/unknown", HttpStatusCode.Unauthorized)]
    [InlineData("/API/unknown", HttpStatusCode.Unauthorized)]
    [InlineData("/api/private.js", HttpStatusCode.Unauthorized)]
    [InlineData("/health/unknown", HttpStatusCode.Unauthorized)]
    [InlineData("/assets/missing.js", HttpStatusCode.NotFound)]
    [InlineData("/assets/missing", HttpStatusCode.NotFound)]
    [InlineData("/missing.json", HttpStatusCode.NotFound)]
    public async Task Backend_and_missing_files_never_fall_back_to_html(string path, HttpStatusCode expected)
    {
        var response = await _client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("Agenda synthetic frontend", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Html_head_has_no_body_and_post_does_not_serve_the_spa()
    {
        using var head = new HttpRequestMessage(HttpMethod.Head, "/atendimento/synthetic");
        var response = await _client.SendAsync(head);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        var post = await _client.PostAsync("/atendimento/synthetic", null);
        Assert.NotEqual(HttpStatusCode.OK, post.StatusCode);
        Assert.NotEqual("text/html", post.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Health_and_authentication_still_use_backend_endpoints()
    {
        var live = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal("Healthy", await live.Content.ReadAsStringAsync());
        Assert.Equal("no-store", live.Headers.CacheControl?.ToString());
        var session = await _client.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
        Assert.Equal("no-store", session.Headers.CacheControl?.ToString());
        Assert.NotEqual("text/html", session.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Foreign_origin_browser_writes_remain_forbidden()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
        request.Headers.Add("Origin", "https://foreign.example.test");
        request.Headers.Add("X-Agenda-Request", "1");
        request.Content = JsonContent.Create(new { email = "synthetic@example.test", senha = "unused" });
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("ORIGEM_INVALIDA", (await response.Content.ReadFromJsonAsync<ApiError>())?.Codigo);
    }

    public void Dispose()
    {
        _client.Dispose();
        _api.Dispose();
        Directory.Delete(_root, recursive: true);
    }
}
