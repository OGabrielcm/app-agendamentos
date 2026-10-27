using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Configuration;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Mcp;

public sealed class AnthropicRouterOptions
{
    public const string Section = "AssistenteAnthropic";
    public bool Enabled { get; set; }
    public string Model { get; set; } = "claude-haiku-5-5";
    public int TimeoutSeconds { get; set; } = 15;
    public int DailyRequestLimit { get; set; } = 500;
}

public sealed class AnthropicRouterOptionsValidator : IValidateOptions<AnthropicRouterOptions>
{
    public ValidateOptionsResult Validate(string? name, AnthropicRouterOptions options)
    {
        if (options.Model != "claude-haiku-5-5" || options.TimeoutSeconds is < 5 or > 60 ||
            options.DailyRequestLimit is < 1 or > 5000)
            return ValidateOptionsResult.Fail("Configure o roteador Anthropic com o Haiku 5.5 e limites válidos.");
        return ValidateOptionsResult.Success;
    }
}

public sealed class AnthropicToolRouter(IAnthropicClient? client, AnthropicRouterOptions options,
    LocalKeywordRouter fallback, TimeProvider time, ILogger<AnthropicToolRouter> logger) : IAssistantToolRouter
{
    private const string ConfirmationField = "confirmacao";
    private readonly object _sync = new();
    private DateOnly _day;
    private int _count;

    public static IAssistantToolRouter Create(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<AnthropicRouterOptions>>().Value;
        var fallback = services.GetRequiredService<LocalKeywordRouter>();
        var key = services.GetRequiredService<IConfiguration>()["ANTHROPIC_API_KEY"];
        if (!options.Enabled || string.IsNullOrWhiteSpace(key) ||
            !services.GetRequiredService<SyntheticStagingActivity>().Enabled)
            return fallback;
        var client = new AnthropicClient
        {
            ApiKey = key,
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
            MaxRetries = 1
        };
        return new AnthropicToolRouter(client, options, fallback, services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<ILogger<AnthropicToolRouter>>());
    }

    public async Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
        CancellationToken ct)
    {
        if (client is null || !TryConsume())
            return await fallback.RouteAsync(message, today, tools, ct);
        try
        {
            var response = await client.Messages.Create(BuildRequest(message, today, tools), ct);
            return ReadRoute(response, tools);
        }
        catch (Exception error) when (!ct.IsCancellationRequested &&
            error is AnthropicException or HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Roteador Anthropic indisponível ({Error}); usando o roteador local.", error.GetType().Name);
            return await fallback.RouteAsync(message, today, tools, ct);
        }
    }

    public MessageCreateParams BuildRequest(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools) => new()
    {
        Model = options.Model,
        MaxTokens = 1024,
        OutputConfig = new OutputConfig { Effort = Effort.Low },
        System = "Você escolhe uma ferramenta da agenda para a mensagem de um profissional autônomo. " +
            $"Hoje é {today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} " +
            $"({today.ToString("dddd", new CultureInfo("pt-BR"))}). " +
            "Use exatamente uma ferramenta quando a mensagem pedir algo que ela faz; caso contrário, responda sem " +
            "ferramenta. Datas em AAAA-MM-DD e horários em HH:MM. Copie nomes de cliente e serviço como foram " +
            "escritos. Não invente valores: omita os campos que a mensagem não informa.",
        Tools = tools.Select(ToTool).Select(x => (ToolUnion)x).ToList(),
        Messages = [new UserMessageParam { Content = message }]
    };

    private static Tool ToTool(IMcpTool tool)
    {
        var properties = new Dictionary<string, JsonElement>();
        if (tool.InputSchema["properties"] is JsonObject source)
            foreach (var (name, schema) in source)
                if (name != ConfirmationField && schema is not null)
                    properties[name] = JsonSerializer.SerializeToElement(schema);
        var required = tool.InputSchema["required"] is JsonArray list
            ? list.Select(x => x?.GetValue<string>()).OfType<string>().Where(x => x != ConfirmationField).ToList()
            : [];
        return new Tool
        {
            Name = tool.Name,
            Description = tool.Description,
            InputSchema = new() { Properties = properties, Required = required }
        };
    }

    private static AssistantRoute? ReadRoute(Message response, IReadOnlyCollection<IMcpTool> tools)
    {
        foreach (var block in response.Content)
        {
            if (!block.TryPickToolUse(out var use) || tools.All(x => x.Name != use.Name)) continue;
            var arguments = new JsonObject();
            foreach (var (name, value) in use.Input)
                if (name != ConfirmationField)
                    arguments[name] = JsonNode.Parse(value.GetRawText());
            return new(use.Name, arguments);
        }
        return null;
    }

    private bool TryConsume()
    {
        lock (_sync)
        {
            var day = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            if (_day != day) { _day = day; _count = 0; }
            if (_count >= options.DailyRequestLimit) return false;
            _count++;
            return true;
        }
    }
}
