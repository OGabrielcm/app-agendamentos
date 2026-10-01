using System.Net;
using System.Text.Json;
using Agendamentos.Api.AI;
using Agendamentos.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Agendamentos.UnitTests;

public sealed class AgendaAssistantTests
{
    private static readonly DateOnly Day = new(2030, 10, 1);

    [Fact]
    public void FreeWindowsMergesOverlappingAdjacentAndClippedBlocks()
    {
        var blocked = new[] { (new TimeOnly(8, 0), new TimeOnly(10, 0)),
            (new TimeOnly(9, 30), new TimeOnly(11, 0)), (new TimeOnly(11, 0), new TimeOnly(12, 0)),
            (new TimeOnly(14, 0), new TimeOnly(17, 0)) };
        var result = AgendaAssistantService.FreeWindows(Day, new(9, 0), new(16, 0), 30, blocked,
            new DateTime(2030, 9, 30));
        Assert.Equal(new[] { (new TimeOnly(12, 0), new TimeOnly(14, 0)) }, result);
    }

    [Fact]
    public void FreeWindowsExcludesPastAndRoundsForwardToNextMinute()
    {
        var now = new DateTime(2030, 10, 1, 10, 10, 0);
        Assert.Empty(AgendaAssistantService.FreeWindows(Day.AddDays(-1), new(9, 0), new(16, 0), 1, [], now));
        Assert.Equal(new TimeOnly(10, 11), Assert.Single(
            AgendaAssistantService.FreeWindows(Day, new(9, 0), new(16, 0), 1, [], now)).Start);
        Assert.Empty(AgendaAssistantService.FreeWindows(Day, new(9, 0), new(10, 20), 30, [], now));
    }

    [Theory]
    [InlineData("remote", "http://localhost:11434/")]
    [InlineData("qwen3:4b", "https://127.0.0.1/")]
    [InlineData("qwen3:4b", "http://127.0.0.1/?destination=remote")]
    [InlineData("qwen3:4b", "http://127.0.0.1/path")]
    [InlineData("qwen3:4b", "http://127.0.0.1@other.example/")]
    [InlineData("qwen3:4b", "http://192.168.1.1/")]
    public void OptionsRejectNonLocalOrUnapprovedModel(string model, string endpoint) =>
        Assert.False(new AgendaAssistantOptionsValidator().Validate(null,
            new() { Model = model, Endpoint = endpoint }).Succeeded);

    [Fact]
    public void InputRequiresExplicitWindowAndAtMostSevenDays()
    {
        Assert.Throws<BusinessException>(() => AgendaAssistantService.Validate(new(
            AgendaAssistantIntent.PeriodosLivres, Day, Day)));
        Assert.Throws<BusinessException>(() => AgendaAssistantService.Validate(new(
            AgendaAssistantIntent.ResumoAgenda, Day, Day.AddDays(7))));
        Assert.Throws<BusinessException>(() => AgendaAssistantService.Validate(new(
            AgendaAssistantIntent.PeriodosLivres, Day, Day, new(10, 0), new(9, 0), 30)));
        AgendaAssistantService.Validate(new(AgendaAssistantIntent.ResumoAgenda, Day, Day.AddDays(6)));
    }

    [Fact]
    public void GroundingRejectsUnknownDuplicateMissingAndChangedKinds()
    {
        AgendaAssistantFact[] facts = [new("f1", "resumo", Day), new("f2", "livre", Day, new(9, 0), new(10, 0))];
        foreach (var selections in new AgendaAssistantSelection[][] {
            [new("unknown", "resumo"), new("f2", "livre")],
            [new("f1", "resumo"), new("f1", "resumo")], [new("f1", "resumo")],
            [new("f1", "livre"), new("f2", "livre")], [new(null!, "resumo"), new("f2", "livre")] })
            Assert.Equal("IA_RESPOSTA_INVALIDA", Assert.Throws<BusinessException>(() =>
                AgendaAssistantGrounding.Render(facts, selections)).Code);
        var lines = AgendaAssistantGrounding.Render(facts, [new("f2", "livre"), new("f1", "resumo")]);
        Assert.Contains("09:00 às 10:00", lines[0].Text);
        Assert.Equal("f2", lines[0].Reference);
    }

    [Fact]
    public void QuotaBoundsConcurrencyAndPerAccountRateAndReleasesLease()
    {
        var quota = new AgendaAssistantQuota(TimeProvider.System, Options.Create(new AgendaAssistantOptions()));
        var actor = Guid.NewGuid();
        using (quota.Enter(actor)) Assert.Equal(429, Assert.Throws<BusinessException>(() => quota.Enter(Guid.NewGuid())).Status);
        Assert.Equal(429, Assert.Throws<BusinessException>(() => quota.Enter(actor)).Status);
        using var next = quota.Enter(Guid.NewGuid());
    }

    [Theory]
    [InlineData("{\"selections\":[{\"reference\":\"wrong\",\"kind\":\"resumo\"}]}", true, "stop")]
    [InlineData("{\"selections\":[{\"reference\":\"f1\",\"kind\":\"resumo\",\"text\":\"inventado\"}]}", true, "stop")]
    [InlineData("{\"selections\":null}", true, "stop")]
    [InlineData("not-json", true, "stop")]
    [InlineData("{\"selections\":[]}", false, "stop")]
    [InlineData("{\"selections\":[]}", true, "length")]
    public async Task TransportRejectsUngroundedOrIncompleteOutput(string output, bool done, string reason)
    {
        using var client = new HttpClient(new ReplyHandler(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { response = output, done, done_reason = reason }))
        }));
        var adapter = new OllamaAgendaAssistantModel(client, Options.Create(new AgendaAssistantOptions { Enabled = true }),
            NullLogger<OllamaAgendaAssistantModel>.Instance);
        Assert.Equal("IA_RESPOSTA_INVALIDA", (await Assert.ThrowsAsync<BusinessException>(() =>
            adapter.OrganizeAsync([new("f1", "resumo", Day)], default))).Code);
    }

    [Fact]
    public async Task TransportSendsOnlyStructuredFactsAndRejectsRedirect()
    {
        using var client = new HttpClient(new ReplyHandler(request =>
        {
            Assert.Equal("127.0.0.1", request.RequestUri!.Host);
            var payload = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var json = JsonDocument.Parse(payload);
            Assert.False(json.RootElement.TryGetProperty("tools", out _));
            Assert.Contains("f1", json.RootElement.GetProperty("prompt").GetString());
            return new(HttpStatusCode.Redirect);
        }));
        var adapter = new OllamaAgendaAssistantModel(client, Options.Create(new AgendaAssistantOptions { Enabled = true }),
            NullLogger<OllamaAgendaAssistantModel>.Instance);
        Assert.Equal("IA_INDISPONIVEL", (await Assert.ThrowsAsync<BusinessException>(() =>
            adapter.OrganizeAsync([new("f1", "resumo", Day)], default))).Code);
    }

    [Fact]
    public async Task CallerCancellationPropagatesAndDisabledModelDoesNotCallTransport()
    {
        using var client = new HttpClient(new ReplyHandler(_ => throw new OperationCanceledException()));
        var adapter = new OllamaAgendaAssistantModel(client, Options.Create(new AgendaAssistantOptions { Enabled = true }),
            NullLogger<OllamaAgendaAssistantModel>.Instance);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.OrganizeAsync([], cancelled.Token));
        var disabled = new OllamaAgendaAssistantModel(client, Options.Create(new AgendaAssistantOptions()),
            NullLogger<OllamaAgendaAssistantModel>.Instance);
        Assert.Equal("IA_INDISPONIVEL", (await Assert.ThrowsAsync<BusinessException>(() =>
            disabled.OrganizeAsync([], default))).Code);
    }

    private sealed class ReplyHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(reply(request));
    }
}
