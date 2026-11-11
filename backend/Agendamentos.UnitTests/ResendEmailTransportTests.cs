using System.Net;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Microsoft.Extensions.Options;

namespace Agendamentos.UnitTests;

public sealed class ResendEmailTransportTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static readonly EmailMessage Message = new("pessoa@example.com", "nao-responda@atendaly.com",
        "Atendaly — Verifique seu e-mail", "Verifique seu e-mail: https://app.atendaly.com/#/verificar-email?token=abc");

    private static ResendEmailTransport Transport(StubHandler handler) => new(new HttpClient(handler), Options.Create(new AccountEmailOptions
    {
        Transport = "provider",
        ProviderApiKey = "re_test_key",
        AppName = "Atendaly",
        Sender = "nao-responda@atendaly.com",
        FrontendOrigin = "https://app.atendaly.com"
    }));

    [Fact]
    public async Task Accepted_message_posts_the_attempt_key_and_returns_the_provider_id()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"id":"4ef9a417-02e9-4d39-ad75-9611e0fcc33c"}""");
        var result = await Transport(handler).SendAsync(Message, "6f1c0d6a4b2e4b7f9d3a2c1b0e9f8a7d", CancellationToken.None);

        Assert.Equal(AccountMessageOutcome.Aceita, result.Outcome);
        Assert.Equal("4ef9a417-02e9-4d39-ad75-9611e0fcc33c", result.ProviderMessageId);
        var (request, body) = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(ResendEmailTransport.Endpoint, request.RequestUri);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal("re_test_key", request.Headers.Authorization?.Parameter);
        Assert.Equal("6f1c0d6a4b2e4b7f9d3a2c1b0e9f8a7d", Assert.Single(request.Headers.GetValues("Idempotency-Key")));
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal("Atendaly <nao-responda@atendaly.com>", json.GetProperty("from").GetString());
        Assert.Equal("pessoa@example.com", Assert.Single(json.GetProperty("to").EnumerateArray()).GetString());
        Assert.Equal(Message.Subject, json.GetProperty("subject").GetString());
        Assert.Equal(Message.Body, json.GetProperty("text").GetString());
        Assert.False(json.TryGetProperty("html", out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task Definitive_rejections_are_failures(HttpStatusCode status)
    {
        var result = await Transport(new StubHandler(status, """{"name":"validation_error"}"""))
            .SendAsync(Message, "key", CancellationToken.None);
        Assert.Equal(AccountMessageOutcome.Falhou, result.Outcome);
        Assert.Null(result.ProviderMessageId);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Responses_without_a_definitive_code_are_ambiguous(HttpStatusCode status)
    {
        var result = await Transport(new StubHandler(status, "")).SendAsync(Message, "key", CancellationToken.None);
        Assert.Equal(AccountMessageOutcome.Ambigua, result.Outcome);
    }

    [Fact]
    public async Task Accepted_response_with_an_unreadable_body_stays_accepted_without_id()
    {
        var result = await Transport(new StubHandler(HttpStatusCode.OK, "not json")).SendAsync(Message, "key", CancellationToken.None);
        Assert.Equal(AccountMessageOutcome.Aceita, result.Outcome);
        Assert.Null(result.ProviderMessageId);
    }

    private sealed class FailingBodyHandler : HttpMessageHandler
    {
        private sealed class BrokenContent : HttpContent
        {
            protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
                throw new IOException("conexão caiu");
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new BrokenContent() });
    }

    [Fact]
    public async Task Accepted_response_whose_body_cannot_be_read_stays_accepted()
    {
        var transport = new ResendEmailTransport(new HttpClient(new FailingBodyHandler()), Options.Create(new AccountEmailOptions
        {
            Transport = "provider",
            ProviderApiKey = "re_test_key",
            AppName = "Atendaly",
            Sender = "nao-responda@atendaly.com",
            FrontendOrigin = "https://app.atendaly.com"
        }));
        var result = await transport.SendAsync(Message, "key", CancellationToken.None);
        Assert.Equal(AccountMessageOutcome.Aceita, result.Outcome);
        Assert.Null(result.ProviderMessageId);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Missing_idempotency_key_is_rejected_before_any_request(string key)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        await Assert.ThrowsAsync<ArgumentException>(() => Transport(handler).SendAsync(Message, key, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }
}
