using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Mcp;
using Agendamentos.Api.Configuration;
using Anthropic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Agendamentos.UnitTests;

public sealed class AnthropicToolRouterTests
{
    private static readonly DateOnly Today = new(2026, 10, 27);

    private sealed class SchemaTool(string name, JsonObject schema) : IMcpTool
    {
        public string Name => name;
        public string Description => $"Ferramenta {name}.";
        public JsonObject InputSchema => schema;
        public Task<McpToolResult> CallAsync(PersonalExportCredential credential, JsonElement arguments,
            CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeApi(Func<HttpResponseMessage> respond, TimeSpan? delay = null) : HttpMessageHandler
    {
        public List<JsonNode> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!);
            if (delay is TimeSpan wait) await Task.Delay(wait, ct);
            return respond();
        }
    }

    private sealed class CountingQuota(int limit) : IAssistantModelQuota
    {
        public int Used { get; private set; }
        public Task<bool> TryConsumeAsync(int dailyLimit, CancellationToken ct)
        {
            if (Used >= limit) return Task.FromResult(false);
            Used++;
            return Task.FromResult(true);
        }
    }

    private static readonly IMcpTool[] Tools =
    [
        new SchemaTool("resumo_financeiro", new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["de"] = new JsonObject { ["type"] = "string" }, ["ate"] = new JsonObject { ["type"] = "string" } },
            ["required"] = new JsonArray("de", "ate")
        }),
        new SchemaTool("criar_atendimento", new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["cliente"] = new JsonObject { ["type"] = "string" },
                ["horario"] = new JsonObject { ["type"] = "string" },
                ["confirmacao"] = new JsonObject { ["type"] = "string" }
            }
        })
    ];

    private static HttpResponseMessage ToolUse(string name, object input) => Json(new
    {
        id = "msg_1",
        type = "message",
        role = "assistant",
        model = "claude-haiku-5-5",
        content = new object[] { new { type = "tool_use", id = "toolu_1", name, input, caller = new { type = "direct" } } },
        stop_reason = "tool_use",
        stop_sequence = (string?)null,
        usage = new { input_tokens = 10, output_tokens = 5 }
    });

    private static HttpResponseMessage Json(object body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private static AnthropicToolRouter Router(FakeApi api, int limit = 500, int timeoutSeconds = 15)
    {
        var options = new AnthropicRouterOptions { Enabled = true, DailyRequestLimit = limit, TimeoutSeconds = timeoutSeconds };
        return new(AnthropicToolRouter.Client("test", options, new HttpClient(api)), options, new LocalKeywordRouter(),
            new CountingQuota(limit), NullLogger<AnthropicToolRouter>.Instance);
    }

    [Fact]
    public async Task Timeout_bounds_the_whole_call_without_new_attempts()
    {
        var api = new FakeApi(() => ToolUse("criar_atendimento", new { cliente = "Ana" }), TimeSpan.FromSeconds(30));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var route = await Router(api, timeoutSeconds: 1).RouteAsync("resultado deste mês", Today, Tools, CancellationToken.None);

        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        Assert.Single(api.Bodies);
        Assert.Equal("resumo_financeiro", route!.Tool);
    }

    [Fact]
    public async Task Server_errors_are_not_retried()
    {
        var api = new FakeApi(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("{\"type\":\"error\",\"error\":{\"type\":\"overloaded_error\",\"message\":\"x\"}}",
                Encoding.UTF8, "application/json")
        });
        await Router(api).RouteAsync("resultado deste mês", Today, Tools, CancellationToken.None);
        Assert.Single(api.Bodies);
    }

    [Fact]
    public async Task Expected_tool_limits_the_tools_offered_to_the_model()
    {
        var api = new FakeApi(() => ToolUse("criar_atendimento", new { horario = "15:00" }));
        var route = await Router(api).RouteAsync("15h", Today, Tools, CancellationToken.None, "criar_atendimento");
        var tools = Assert.Single(api.Bodies)["tools"]!.AsArray();
        Assert.Equal("criar_atendimento", Assert.Single(tools)!["name"]!.GetValue<string>());
        Assert.Equal("15:00", route!.Arguments["horario"]!.GetValue<string>());
    }

    [Fact]
    public async Task Request_uses_haiku_low_effort_and_hides_the_confirmation_field()
    {
        var api = new FakeApi(() => ToolUse("resumo_financeiro", new { de = "2026-10-01", ate = "2026-10-27" }));
        await Router(api).RouteAsync("meu balanço", Today, Tools, CancellationToken.None);

        var body = Assert.Single(api.Bodies);
        Assert.Equal("claude-haiku-5-5", body["model"]!.GetValue<string>());
        Assert.Equal("low", body["output_config"]!["effort"]!.GetValue<string>());
        Assert.Contains("2026-10-27", body["system"]!.ToJsonString());
        Assert.Equal("meu balanço", body["messages"]![0]!["content"]!.GetValue<string>());
        var create = body["tools"]!.AsArray().Single(x => x!["name"]!.GetValue<string>() == "criar_atendimento")!;
        Assert.Null(create["input_schema"]!["properties"]!["confirmacao"]);
        Assert.NotNull(create["input_schema"]!["properties"]!["horario"]);
    }

    [Fact]
    public async Task Tool_use_becomes_the_route_without_a_confirmation_token()
    {
        var api = new FakeApi(() => ToolUse("criar_atendimento",
            new { cliente = "Ana Souza", horario = "14:00", confirmacao = "forjado" }));
        var route = await Router(api).RouteAsync("marca a Ana às 14h", Today, Tools, CancellationToken.None);

        Assert.Equal("criar_atendimento", route!.Tool);
        Assert.Equal("Ana Souza", route.Arguments["cliente"]!.GetValue<string>());
        Assert.Equal("14:00", route.Arguments["horario"]!.GetValue<string>());
        Assert.False(route.Arguments.ContainsKey("confirmacao"));
    }

    [Fact]
    public async Task Unknown_tool_or_plain_text_returns_no_route()
    {
        var unknown = await Router(new FakeApi(() => ToolUse("apagar_tudo", new { })))
            .RouteAsync("apaga tudo", Today, Tools, CancellationToken.None);
        var text = await Router(new FakeApi(() => Json(new
        {
            id = "msg_2",
            type = "message",
            role = "assistant",
            model = "claude-haiku-5-5",
            content = new object[] { new { type = "text", text = "Não sei ajudar com isso." } },
            stop_reason = "end_turn",
            stop_sequence = (string?)null,
            usage = new { input_tokens = 10, output_tokens = 5 }
        }))).RouteAsync("qual a capital da França?", Today, Tools, CancellationToken.None);

        Assert.Null(unknown);
        Assert.Null(text);
    }

    private sealed class FailingQuota : IAssistantModelQuota
    {
        public Task<bool> TryConsumeAsync(int dailyLimit, CancellationToken ct) =>
            throw new InvalidOperationException("banco indisponível");
    }

    [Fact]
    public async Task Quota_failure_falls_back_to_the_local_router_without_calling_the_api()
    {
        var api = new FakeApi(() => ToolUse("criar_atendimento", new { cliente = "Bruno" }));
        var options = new AnthropicRouterOptions { Enabled = true };
        var router = new AnthropicToolRouter(AnthropicToolRouter.Client("test", options, new HttpClient(api)), options,
            new LocalKeywordRouter(), new FailingQuota(), NullLogger<AnthropicToolRouter>.Instance);

        var route = await router.RouteAsync("resultado deste mês", Today, Tools, CancellationToken.None);

        Assert.Empty(api.Bodies);
        Assert.Equal("resumo_financeiro", route!.Tool);
    }

    [Fact]
    public async Task Answer_without_a_tool_lets_the_local_router_try()
    {
        var api = new FakeApi(() => Json(new
        {
            id = "msg_3",
            type = "message",
            role = "assistant",
            model = "claude-haiku-5-5",
            content = new object[] { new { type = "text", text = "..." } },
            stop_reason = "max_tokens",
            stop_sequence = (string?)null,
            usage = new { input_tokens = 10, output_tokens = 1024 }
        }));

        var route = await Router(api).RouteAsync("resultado deste mês", Today, Tools, CancellationToken.None);

        Assert.Single(api.Bodies);
        Assert.Equal("resumo_financeiro", route!.Tool);
    }

    [Fact]
    public async Task Api_failure_falls_back_to_the_local_router()
    {
        var api = new FakeApi(() => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("{\"type\":\"error\",\"error\":{\"type\":\"api_error\",\"message\":\"x\"}}",
                Encoding.UTF8, "application/json")
        });
        var route = await Router(api).RouteAsync("resultado deste mês", Today, Tools, CancellationToken.None);

        Assert.Single(api.Bodies);
        Assert.Equal("resumo_financeiro", route!.Tool);
        Assert.Equal("2026-10-01", route.Arguments["de"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false, "chave", true, false)]
    [InlineData(true, null, true, false)]
    [InlineData(true, "chave", false, false)]
    [InlineData(true, "chave", true, true)]
    public void Haiku_is_used_only_when_enabled_with_a_key_in_synthetic_staging(bool enabled, string? key,
        bool staging, bool expected)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(TimeProvider.System)
            .AddSingleton(new SyntheticStagingActivity(TimeProvider.System, staging))
            .AddSingleton(Options.Create(new AnthropicRouterOptions { Enabled = enabled }))
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["ANTHROPIC_API_KEY"] = key }).Build())
            .AddSingleton<LocalKeywordRouter>()
            .AddSingleton<IAssistantModelQuota>(new CountingQuota(10))
            .BuildServiceProvider();

        var router = AnthropicToolRouter.Create(services);

        Assert.Equal(expected, router is AnthropicToolRouter);
    }

    [Fact]
    public async Task Daily_limit_stops_calling_the_api_and_uses_the_local_router()
    {
        var api = new FakeApi(() => ToolUse("criar_atendimento", new { cliente = "Bruno" }));
        var router = Router(api, limit: 1);
        await router.RouteAsync("marca o Bruno", Today, Tools, CancellationToken.None);
        var second = await router.RouteAsync("resultado deste mês", Today, Tools, CancellationToken.None);

        Assert.Single(api.Bodies);
        Assert.Equal("resumo_financeiro", second!.Tool);
    }

    [Theory]
    [InlineData(true, "chave", true, false, true)]
    [InlineData(true, "chave", false, false, false)]
    [InlineData(true, "chave", false, true, true)]
    [InlineData(false, "chave", false, true, false)]
    [InlineData(true, "", false, true, false)]
    [InlineData(true, null, true, true, false)]
    public void Model_runs_outside_synthetic_staging_only_with_real_data_allowed(bool enabled, string? key,
        bool syntheticStaging, bool realData, bool expected) =>
        Assert.Equal(expected, AnthropicToolRouter.UsesModel(
            new AnthropicRouterOptions { Enabled = enabled, RealData = realData }, key, syntheticStaging));
}
