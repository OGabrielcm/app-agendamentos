using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Mcp;

public sealed record McpToolResult(object Data, string Text);

public interface IMcpTool
{
    string Name { get; }
    string Description { get; }
    JsonObject InputSchema { get; }
    Task<McpToolResult> CallAsync(PersonalExportCredential credential, JsonElement arguments, CancellationToken ct);
}

public sealed class McpServer(IEnumerable<IMcpTool> tools, IDbContextFactory<AppDbContext> contexts, TimeProvider clock)
{
    public const string ProtocolVersion = "2025-06-18";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<string, IMcpTool> _tools = tools.ToDictionary(x => x.Name, StringComparer.Ordinal);

    public IReadOnlyCollection<IMcpTool> Tools => _tools.Values;

    public async Task<JsonObject?> HandleAsync(PersonalExportCredential credential, JsonElement request, CancellationToken ct)
    {
        if (request.ValueKind != JsonValueKind.Object ||
            !request.TryGetProperty("jsonrpc", out var version) || version.ValueKind != JsonValueKind.String ||
            version.GetString() != "2.0" ||
            !request.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
            return Error(null, -32600, "Requisição JSON-RPC inválida.");
        var id = request.TryGetProperty("id", out var idElement) ? JsonNode.Parse(idElement.GetRawText()) : null;
        var notification = !request.TryGetProperty("id", out _);
        var parameters = request.TryGetProperty("params", out var p) ? p : default;
        var method = methodElement.GetString();
        await VerifyAsync(credential, ct);
        if (notification) return null;
        return method switch
        {
            "initialize" => Result(id, new JsonObject
            {
                ["protocolVersion"] = ProtocolVersion,
                ["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = false } },
                ["serverInfo"] = new JsonObject { ["name"] = "app-agendamentos", ["version"] = "1.0.0" }
            }),
            "ping" => Result(id, new JsonObject()),
            "tools/list" => Result(id, new JsonObject
            {
                ["tools"] = new JsonArray(_tools.Values.OrderBy(x => x.Name, StringComparer.Ordinal)
                    .Select(x => (JsonNode)new JsonObject
                    {
                        ["name"] = x.Name,
                        ["description"] = x.Description,
                        ["inputSchema"] = x.InputSchema.DeepClone()
                    }).ToArray())
            }),
            "tools/call" => await CallAsync(credential, id, parameters, ct),
            _ => Error(id, -32601, "Método não suportado.")
        };
    }

    public async Task<McpToolResult> CallToolAsync(PersonalExportCredential credential, string name,
        JsonElement arguments, CancellationToken ct)
    {
        if (!_tools.TryGetValue(name, out var tool)) throw new BusinessException(404, "FERRAMENTA_DESCONHECIDA",
            "Ferramenta desconhecida.");
        await VerifyAsync(credential, ct);
        return await tool.CallAsync(credential, arguments.ValueKind == JsonValueKind.Object ? arguments :
            JsonDocument.Parse("{}").RootElement, ct);
    }

    private async Task<JsonObject> CallAsync(PersonalExportCredential credential, JsonNode? id,
        JsonElement parameters, CancellationToken ct)
    {
        if (parameters.ValueKind != JsonValueKind.Object ||
            !parameters.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
            return Error(id, -32602, "Parâmetros inválidos.");
        var name = nameElement.GetString()!;
        if (!_tools.ContainsKey(name)) return Error(id, -32602, "Ferramenta desconhecida.");
        var arguments = parameters.TryGetProperty("arguments", out var a) && a.ValueKind == JsonValueKind.Object
            ? a : JsonDocument.Parse("{}").RootElement;
        try
        {
            var result = await CallToolAsync(credential, name, arguments, ct);
            return Result(id, new JsonObject
            {
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = result.Text }),
                ["structuredContent"] = JsonSerializer.SerializeToNode(result.Data, Json),
                ["isError"] = false
            });
        }
        catch (BusinessException error) when (error.Status is not 401)
        {
            return Result(id, new JsonObject
            {
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = error.Message }),
                ["structuredContent"] = new JsonObject { ["codigo"] = error.Code, ["mensagem"] = error.Message },
                ["isError"] = true
            });
        }
    }

    private async Task VerifyAsync(PersonalExportCredential credential, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
    }

    private static JsonObject Result(JsonNode? id, JsonObject result) =>
        new() { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["result"] = result };

    private static JsonObject Error(JsonNode? id, int code, string message) =>
        new() { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["error"] = new JsonObject { ["code"] = code, ["message"] = message } };
}
