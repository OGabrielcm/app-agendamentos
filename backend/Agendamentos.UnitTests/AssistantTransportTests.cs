using System.Net;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.AI;
using Agendamentos.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Agendamentos.UnitTests;

public sealed class AssistantTransportTests
{
    [Fact]
    public async Task DisabledConfigurationNeverCallsTransport()
    {
        var handler = new FakeHandler("{}");
        var interpreter = Create(handler, false);
        Assert.Equal(503, (await Assert.ThrowsAsync<BusinessException>(() => interpreter.InterpretAsync("Corte amanhã", DateTime.UtcNow, "Etc/UTC", default))).Status);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("{\"done\":false,\"response\":\"{}\"}")]
    [InlineData("{\"done\":true,\"done_reason\":\"length\",\"response\":\"{}\"}")]
    [InlineData("{\"done\":true,\"done_reason\":\"stop\",\"response\":\"{oops}\"}")]
    [InlineData("{\"done\":true,\"done_reason\":\"stop\",\"response\":null}")]
    [InlineData("null")]
    public async Task MalformedOrTruncatedOutputHasRecoverableError(string response)
    {
        var handler = new FakeHandler(response);
        Assert.Equal(502, (await Assert.ThrowsAsync<BusinessException>(() => Create(handler).InterpretAsync("Corte amanhã", DateTime.UtcNow, "Etc/UTC", default))).Status);
    }

    [Fact]
    public async Task RealAdapterUsesSchemaWithoutToolsOrCatalogAndHonorsLocalClock()
    {
        var intent = new BookingIntent("agendar", "Maria", "corte", null, "2026-09-09", "tarde", null);
        var handler = new FakeHandler(JsonSerializer.Serialize(new { done = true, done_reason = "stop", response = JsonSerializer.Serialize(intent, new JsonSerializerOptions(JsonSerializerDefaults.Web)) }));
        var parsed = await Create(handler).InterpretAsync("Corte amanhã à tarde para Maria", new(2026, 9, 8, 10, 0, 0), "America/Fortaleza", default);
        Assert.Equal(intent, parsed);
        var request = JsonDocument.Parse(handler.Body!).RootElement;
        Assert.False(request.GetProperty("stream").GetBoolean());
        Assert.False(request.GetProperty("think").GetBoolean());
        Assert.Equal("object", request.GetProperty("format").GetProperty("type").GetString());
        Assert.Contains("2026-09-08 10:00", request.GetProperty("system").GetString());
        Assert.False(request.TryGetProperty("tools", out _));
        Assert.False(request.TryGetProperty("catalog", out _));
        Assert.Equal("http://127.0.0.1:11434/api/generate", handler.Url);
    }
    private static OllamaInterpreter Create(FakeHandler handler, bool enabled = true)
    {
        var options = Options.Create(new AssistantOptions { Enabled = enabled });
        return new(new HttpClient(handler), options, new(TimeProvider.System, options), NullLogger<OllamaInterpreter>.Instance);
    }
    private sealed class FakeHandler(string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Body { get; private set; }
        public string? Url { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++; Body = await request.Content!.ReadAsStringAsync(ct); Url = request.RequestUri!.ToString();
            return new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
