using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.Mcp;

public sealed record AssistantChatInput([MaxLength(500)] string? Mensagem, [MaxLength(2000)] string? Confirmacao = null);
public sealed record AssistantChatReply(string Resposta, string? Ferramenta, string? Situacao, bool Erro,
    JsonNode? Dados, string? Confirmacao);
public sealed record AssistantRoute(string Tool, JsonObject Arguments);

public interface IAssistantToolRouter
{
    Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
        CancellationToken ct);
}

public sealed class AssistantChatService(McpServer server, IAssistantToolRouter router, AgendaClock agendaClock)
{
    public const string Help = "Posso mostrar o balanço de um período, os clientes mais assíduos ou preparar um " +
        "atendimento para você confirmar. Exemplos: \"como foi meu balanço nos últimos 3 meses?\", " +
        "\"quem são meus clientes mais assíduos?\", \"marcar corte para Ana Souza amanhã às 14:00\".";

    public async Task<AssistantChatReply> ReplyAsync(PersonalExportCredential credential, AssistantChatInput input,
        CancellationToken ct)
    {
        AssistantRoute? route;
        if (!string.IsNullOrWhiteSpace(input.Confirmacao))
            route = new("criar_atendimento", new JsonObject { ["confirmacao"] = input.Confirmacao.Trim() });
        else if (string.IsNullOrWhiteSpace(input.Mensagem))
            throw BusinessException.Invalid();
        else
            route = await router.RouteAsync(input.Mensagem.Trim(), DateOnly.FromDateTime(agendaClock.LocalNow),
                server.Tools, ct);
        if (route is null || server.Tools.All(x => x.Name != route.Tool))
            return new(Help, null, "nao_entendido", false, null, null);
        var arguments = JsonDocument.Parse(route.Arguments.ToJsonString()).RootElement;
        try
        {
            var result = await server.CallToolAsync(credential, route.Tool, arguments, ct);
            var data = JsonSerializer.SerializeToNode(result.Data, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var situation = data?["situacao"]?.GetValue<string>();
            var confirmation = data?["confirmacao"]?.GetValue<string>();
            return new(result.Text, route.Tool, situation, false, data, confirmation);
        }
        catch (BusinessException error) when (error.Status is not 401)
        {
            return new(error.Message, route.Tool, error.Code, true, null, null);
        }
    }
}

public sealed partial class LocalKeywordRouter : IAssistantToolRouter
{
    public Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
        CancellationToken ct)
    {
        var text = Normalize(message);
        AssistantRoute? route = null;
        if (CreateIntent().IsMatch(text))
            route = Create(message, text, today);
        else if (LoyalIntent().IsMatch(text))
            route = Period("clientes_assiduos", text, today, 3);
        else if (FinanceIntent().IsMatch(text))
            route = Period("resumo_financeiro", text, today, 1);
        return Task.FromResult(route);
    }

    private static AssistantRoute Period(string tool, string text, DateOnly today, int defaultMonths)
    {
        var month = new DateOnly(today.Year, today.Month, 1);
        DateOnly from, to;
        if (LastMonths().Match(text) is { Success: true } last)
        {
            var count = Math.Clamp(int.Parse(last.Groups[1].Value, CultureInfo.InvariantCulture), 1, 12);
            from = month.AddMonths(1 - count);
            to = today;
        }
        else if (text.Contains("mes passado", StringComparison.Ordinal))
        {
            from = month.AddMonths(-1);
            to = month.AddDays(-1);
        }
        else if (text.Contains("este mes", StringComparison.Ordinal) || text.Contains("mes atual", StringComparison.Ordinal) ||
            text.Contains("deste mes", StringComparison.Ordinal))
        {
            from = month;
            to = today;
        }
        else
        {
            from = month.AddMonths(1 - defaultMonths);
            to = today;
        }
        return new(tool, new JsonObject
        {
            ["de"] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["ate"] = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        });
    }

    private static AssistantRoute Create(string original, string text, DateOnly today)
    {
        var arguments = new JsonObject();
        if (ForCustomer().Match(original) is { Success: true } customer)
            arguments["cliente"] = customer.Groups[1].Value.Trim();
        if (ServiceBeforeCustomer().Match(original) is { Success: true } service)
            arguments["servico"] = service.Groups[1].Value.Trim();
        DateOnly? date = text.Contains("depois de amanha", StringComparison.Ordinal) ? today.AddDays(2)
            : text.Contains("amanha", StringComparison.Ordinal) ? today.AddDays(1)
            : text.Contains("hoje", StringComparison.Ordinal) ? today : null;
        if (DayMonth().Match(text) is { Success: true } explicitDate)
        {
            var day = int.Parse(explicitDate.Groups[1].Value, CultureInfo.InvariantCulture);
            var month = int.Parse(explicitDate.Groups[2].Value, CultureInfo.InvariantCulture);
            var year = explicitDate.Groups[3].Success
                ? int.Parse(explicitDate.Groups[3].Value, CultureInfo.InvariantCulture) : today.Year;
            if (year < 100) year += 2000;
            if (month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
            {
                var parsed = new DateOnly(year, month, day);
                date = !explicitDate.Groups[3].Success && parsed < today ? parsed.AddYears(1) : parsed;
            }
        }
        if (date is DateOnly value) arguments["data"] = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Time().Match(text) is { Success: true } time)
        {
            var hour = int.Parse(time.Groups[1].Success ? time.Groups[1].Value : time.Groups[4].Value,
                CultureInfo.InvariantCulture);
            var minuteGroup = time.Groups[2].Success ? time.Groups[2] : time.Groups[3];
            var minute = minuteGroup.Success ? int.Parse(minuteGroup.Value, CultureInfo.InvariantCulture) : 0;
            if (hour is >= 0 and <= 23 && minute is >= 0 and <= 59)
                arguments["horario"] = $"{hour:00}:{minute:00}";
        }
        return new("criar_atendimento", arguments);
    }

    private static string Normalize(string value)
    {
        var decomposed = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(character);
        return builder.ToString();
    }

    [GeneratedRegex(@"\b(marca|marcar|marque|agendar|agende|criar|crie)\b")]
    private static partial Regex CreateIntent();
    [GeneratedRegex(@"\b(assiduos?|frequentes?|fieis|mais vieram|mais atendid|melhores clientes)\b")]
    private static partial Regex LoyalIntent();
    [GeneratedRegex(@"\b(balanco|financeiro|faturamento|faturei|recebi|lucro|resultado|ganhei)\b")]
    private static partial Regex FinanceIntent();
    [GeneratedRegex(@"ultimos?\s+(\d{1,2})\s+mes")]
    private static partial Regex LastMonths();
    [GeneratedRegex(@"\bpara\s+(?:o\s+|a\s+)?(.+?)(?=\s+(?:no\b|na\b|em\b|dia\b|amanh|hoje\b|depois\b|as\b|às\b|a partir\b|\d)|,|\.|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ForCustomer();
    [GeneratedRegex(@"\b(?:marcar|marca|marque|agendar|agende|criar|crie)\s+(?:um\s+|uma\s+|o\s+|a\s+)?(?:atendimento\s+de\s+)?(.+?)\s+para\b", RegexOptions.IgnoreCase)]
    private static partial Regex ServiceBeforeCustomer();
    [GeneratedRegex(@"\b(\d{1,2})/(\d{1,2})(?:/(\d{2,4}))?\b")]
    private static partial Regex DayMonth();
    [GeneratedRegex(@"\b(\d{1,2})(?::(\d{2})|h(\d{2})?)(?!\d)|\bas\s+(\d{1,2})(?![:h\d])")]
    private static partial Regex Time();
}
