using System.Text.Json;
using Agendamentos.Api.AI;
using Agendamentos.Api.Services;
using Microsoft.Extensions.Options;

namespace Agendamentos.UnitTests;

public sealed class AssistantTests
{
    [Fact]
    public void StructuredOutputMustContainEveryField()
    {
        Assert.Throws<JsonException>(() => OllamaInterpreter.Parse("{}"));
        var intent = OllamaInterpreter.Parse("""{"intent":"agendar","customer":"Maria","service":"Corte","provider":null,"date":"2026-09-10","period":"tarde","time":null}""");
        Assert.Equal("Maria", intent.Customer);
        Assert.Null(intent.Provider);
    }

    [Theory]
    [InlineData("{\"intent\":\"apagar\",\"customer\":null,\"service\":null,\"provider\":null,\"date\":null,\"period\":null,\"time\":null}")]
    [InlineData("{\"intent\":\"agendar\",\"customer\":null,\"service\":null,\"provider\":null,\"date\":\"2026-02-30\",\"period\":null,\"time\":null}")]
    [InlineData("{\"intent\":\"agendar\",\"customer\":null,\"service\":null,\"provider\":null,\"date\":null,\"period\":\"madrugada\",\"time\":null}")]
    [InlineData("{\"intent\":\"agendar\",\"customer\":null,\"service\":null,\"provider\":null,\"date\":null,\"period\":null,\"time\":\"24:00\"}")]
    public void InvalidModelValuesCannotBecomeDrafts(string json) => Assert.Throws<BusinessException>(() => OllamaInterpreter.Parse(json));

    [Fact]
    public void NamesIgnoreAccentsButDoNotGuessBetweenTwoMatches()
    {
        var first = new AssistantChoice(Guid.NewGuid(), "João Silva");
        var second = new AssistantChoice(Guid.NewGuid(), "João Souza");
        Assert.Equal(2, AssistantService.Match([first, second], "joao").Count);
        Assert.Equal(first.Id, Assert.Single(AssistantService.Match([first, second], "João Silva")).Id);
        Assert.Empty(AssistantService.Match([first, second], "Pedro"));
        Assert.Empty(AssistantService.Match([first, second], null));
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("http://localhost/")]
    [InlineData("http://127.0.0.1/path")]
    [InlineData("http://127.0.0.1/?redirect=external")]
    public void ModelTransportIsRestrictedToExplicitLoopback(string endpoint) =>
        Assert.True(new AssistantOptionsValidator().Validate(null, new() { Enabled = true, Endpoint = endpoint }).Failed);

    [Fact]
    public async Task LocalQuotaSerializesInferenceAndCountsFailedAttempts()
    {
        var quota = new AssistantQuota(TimeProvider.System, Options.Create(new AssistantOptions { DailyRequestLimit = 2 }));
        var first = await quota.EnterAsync(default);
        Assert.Equal(429, (await Assert.ThrowsAsync<BusinessException>(() => quota.EnterAsync(default))).Status);
        first.Dispose(); first.Dispose();
        using (await quota.EnterAsync(default)) { }
        Assert.Equal(429, (await Assert.ThrowsAsync<BusinessException>(() => quota.EnterAsync(default))).Status);
    }
}
