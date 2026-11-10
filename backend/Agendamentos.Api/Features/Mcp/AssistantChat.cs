using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.DataProtection;

namespace Agendamentos.Api.Mcp;

public sealed record AssistantChatInput([MaxLength(500)] string? Mensagem, [MaxLength(2000)] string? Confirmacao = null,
    [MaxLength(4000)] string? Continuacao = null, Guid? Escolha = null);
public sealed record AssistantChatReply(string Resposta, string? Ferramenta, string? Situacao, bool Erro,
    JsonNode? Dados, string? Confirmacao, string? Continuacao = null);
public sealed record AssistantRoute(string Tool, JsonObject Arguments);

public interface IAssistantToolRouter
{
    Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
        CancellationToken ct, string? expectedTool = null);
}

public sealed class AssistantChatService(McpServer server, IAssistantToolRouter router, AgendaClock agendaClock,
    IDataProtectionProvider protection, TimeProvider clock)
{
    private const string ConfirmationField = "confirmacao";
    private static readonly TimeSpan ContinuationLifetime = TimeSpan.FromMinutes(10);
    private static readonly HashSet<string> Questions = ["informar_cliente", "informar_servico", "informar_data",
        "informar_horario", "escolher_cliente", "escolher_servico"];
    private sealed record Pending(Guid Actor, string Tool, string Situation, string Arguments);

    private ITimeLimitedDataProtector Protector =>
        protection.CreateProtector("Assistente.Conversa.Continuacao.v1").ToTimeLimitedDataProtector();

    public const string Help = "Posso mostrar o balanço de um período, os clientes mais assíduos ou preparar um " +
        "atendimento para você confirmar. Exemplos: \"como foi meu balanço nos últimos 3 meses?\", " +
        "\"quem são meus clientes mais assíduos?\", \"marcar corte para Ana Souza amanhã às 14:00\".";

    public async Task<AssistantChatReply> ReplyAsync(PersonalExportCredential credential, AssistantChatInput input,
        CancellationToken ct)
    {
        AssistantRoute? route;
        if (!string.IsNullOrWhiteSpace(input.Confirmacao))
            route = new("criar_atendimento", new JsonObject { [ConfirmationField] = input.Confirmacao.Trim() });
        else if (!string.IsNullOrWhiteSpace(input.Continuacao))
        {
            try
            {
                route = await ContinueAsync(credential.Actor, input, ct);
            }
            catch (BusinessException error) when (error.Code == "CONTINUACAO_INVALIDA")
            {
                return new(error.Message, null, error.Code, true, null, null);
            }
        }
        else if (string.IsNullOrWhiteSpace(input.Mensagem))
            throw BusinessException.Invalid();
        else
        {
            route = await router.RouteAsync(input.Mensagem.Trim(), DateOnly.FromDateTime(agendaClock.LocalNow),
                server.Tools, ct);
            route?.Arguments.Remove(ConfirmationField);
        }
        if (route is null || server.Tools.All(x => x.Name != route.Tool))
            return new(Help, null, "nao_entendido", false, null, null);
        var arguments = JsonDocument.Parse(route.Arguments.ToJsonString()).RootElement;
        try
        {
            var result = await server.CallToolAsync(credential, route.Tool, arguments, ct);
            var data = JsonSerializer.SerializeToNode(result.Data, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var situation = data?["situacao"]?.GetValue<string>();
            var confirmation = data?["confirmacao"]?.GetValue<string>();
            var continuation = situation is not null && Questions.Contains(situation)
                ? Continue(credential.Actor, route, situation, data) : null;
            return new(result.Text, route.Tool, situation, false, data, confirmation, continuation);
        }
        catch (BusinessException error) when (error.Status is not 401)
        {
            return new(error.Message, route.Tool, error.Code, true, null, null);
        }
    }

    private async Task<AssistantRoute> ContinueAsync(Guid actor, AssistantChatInput input, CancellationToken ct)
    {
        Pending? pending;
        try
        {
            pending = JsonSerializer.Deserialize<Pending>(Protector.Unprotect(input.Continuacao!.Trim()));
        }
        catch (Exception error) when (error is System.Security.Cryptography.CryptographicException or JsonException or FormatException)
        {
            pending = null;
        }
        if (pending is null || pending.Actor != actor)
            throw new BusinessException(409, "CONTINUACAO_INVALIDA",
                "Essa conversa venceu ou não pertence a esta conta. Comece o pedido de novo.");
        if (input.Escolha is null && string.IsNullOrWhiteSpace(input.Mensagem)) throw BusinessException.Invalid();
        var arguments = JsonNode.Parse(pending.Arguments)!.AsObject();
        if (input.Escolha is Guid choice && pending.Situation is "escolher_cliente" or "escolher_servico")
        {
            var kind = pending.Situation == "escolher_cliente" ? "cliente" : "servico";
            arguments.Remove(kind);
            arguments[kind + "_id"] = choice.ToString();
        }
        if (!string.IsNullOrWhiteSpace(input.Mensagem) &&
            await router.RouteAsync(input.Mensagem.Trim(), DateOnly.FromDateTime(agendaClock.LocalNow), server.Tools,
                ct, pending.Tool) is { } answer && answer.Tool == pending.Tool)
            foreach (var (name, value) in answer.Arguments)
                if (name != ConfirmationField && value is not null)
                    arguments[name] = value.DeepClone();
        if (!string.IsNullOrWhiteSpace(input.Mensagem) && pending.Situation is "informar_cliente" or "informar_servico")
        {
            var kind = pending.Situation == "informar_cliente" ? "cliente" : "servico";
            if (!arguments.ContainsKey(kind) && !arguments.ContainsKey(kind + "_id"))
                arguments[kind] = input.Mensagem.Trim();
        }
        arguments.Remove(ConfirmationField);
        return new(pending.Tool, arguments);
    }

    private string Continue(Guid actor, AssistantRoute route, string situation, JsonNode? data)
    {
        var arguments = route.Arguments.DeepClone().AsObject();
        if (data?["clienteId"]?.GetValue<string>() is { } customer)
        {
            arguments.Remove("cliente");
            arguments["cliente_id"] = customer;
        }
        if (data?["servicoId"]?.GetValue<string>() is { } service)
        {
            arguments.Remove("servico");
            arguments["servico_id"] = service;
        }
        if (data?["data"]?.GetValue<string>() is { } date) arguments["data"] = date;
        arguments.Remove(ConfirmationField);
        return Protector.Protect(JsonSerializer.Serialize(new Pending(actor, route.Tool, situation,
            arguments.ToJsonString())), clock.GetUtcNow().Add(ContinuationLifetime));
    }
}

public sealed partial class LocalKeywordRouter : IAssistantToolRouter
{
    public Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
        CancellationToken ct, string? expectedTool = null)
    {
        if (expectedTool == "criar_atendimento")
            return Task.FromResult<AssistantRoute?>(Create(message, Normalize(message), today));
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
            var count = Math.Max(1, int.Parse(last.Groups[1].Value, CultureInfo.InvariantCulture));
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
