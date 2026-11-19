using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Agendamentos.Api.Accounts;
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
    /// <summary>
    /// Libera o modelo fora do staging sintético, com dados reais. Decisão de Gabriel em 19/11/2026 para a produção,
    /// com chave própria e teto de gasto no console da Anthropic. Sem isso o modelo só roda no staging sintético.
    /// </summary>
    public bool RealData { get; set; }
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

public interface IAssistantModelQuota
{
    Task<bool> TryConsumeAsync(int dailyLimit, CancellationToken ct);
}

public sealed class AuditAssistantModelQuota(IDbContextFactory<AppDbContext> contexts, TimeProvider time)
    : IAssistantModelQuota
{
    public const string Action = "Assistente.ModeloConsultado";

    public async Task<bool> TryConsumeAsync(int dailyLimit, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var day = now.Date;
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtext('assistente-modelo-cota'))", ct);
        if (await db.AuditEvents.CountAsync(x => x.Action == Action && x.OccurredAt >= day, ct) >= dailyLimit)
            return false;
        db.AuditEvents.Add(new AuditEvent { Action = Action, OccurredAt = now });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}

public sealed class AnthropicToolRouter(IAnthropicClient? client, AnthropicRouterOptions options,
    LocalKeywordRouter fallback, IAssistantModelQuota quota, ILogger<AnthropicToolRouter> logger) : IAssistantToolRouter
{
    private const string ConfirmationField = "confirmacao";

    public static IAssistantToolRouter Create(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<AnthropicRouterOptions>>().Value;
        var fallback = services.GetRequiredService<LocalKeywordRouter>();
        var key = services.GetRequiredService<IConfiguration>()["ANTHROPIC_API_KEY"];
        if (!UsesModel(options, key, services.GetRequiredService<SyntheticStagingActivity>().Enabled))
            return fallback;
        return new AnthropicToolRouter(Client(key!, options), options, fallback,
            services.GetRequiredService<IAssistantModelQuota>(), services.GetRequiredService<ILogger<AnthropicToolRouter>>());
    }

    public static bool UsesModel(AnthropicRouterOptions options, string? key, bool syntheticStaging) =>
        options.Enabled && !string.IsNullOrWhiteSpace(key) && (syntheticStaging || options.RealData);

    public static AnthropicClient Client(string key, AnthropicRouterOptions options, HttpClient? http = null)
    {
        var timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        return http is null
            ? new AnthropicClient { ApiKey = key, Timeout = timeout, MaxRetries = 0 }
            : new AnthropicClient { ApiKey = key, Timeout = timeout, MaxRetries = 0, HttpClient = http };
    }

    public async Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
        CancellationToken ct, string? expectedTool = null)
    {
        if (client is null) return await fallback.RouteAsync(message, today, tools, ct, expectedTool);
        var offered = expectedTool is null ? tools : tools.Where(x => x.Name == expectedTool).ToList();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            if (!await quota.TryConsumeAsync(options.DailyRequestLimit, deadline.Token))
                return await fallback.RouteAsync(message, today, tools, ct, expectedTool);
            var response = await client.Messages.Create(BuildRequest(message, today, offered), deadline.Token);
            return ReadRoute(response, offered) ?? await fallback.RouteAsync(message, today, tools, ct, expectedTool);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Roteador Anthropic indisponível ({Error}); usando o roteador local.", error.GetType().Name);
            return await fallback.RouteAsync(message, today, tools, ct, expectedTool);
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
}
