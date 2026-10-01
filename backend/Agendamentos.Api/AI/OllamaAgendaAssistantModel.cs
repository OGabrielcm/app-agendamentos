using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.AI;

public sealed class OllamaAgendaAssistantModel(HttpClient client, IOptions<AgendaAssistantOptions> options,
    ILogger<OllamaAgendaAssistantModel> logger) : IAgendaAssistantModel
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };
    private sealed record ModelResponse(IReadOnlyList<AgendaAssistantSelection> Selections);

    public async Task<IReadOnlyList<AgendaAssistantSelection>> OrganizeAsync(
        IReadOnlyList<AgendaAssistantFact> facts, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.Enabled) throw AgendaAssistantGrounding.Unavailable();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(config.TimeoutSeconds));
        var watch = Stopwatch.StartNew();
        var success = false;
        try
        {
            var schema = new
            {
                type = "object",
                additionalProperties = false,
                required = new[] { "selections" },
                properties = new
                {
                    selections = new
                    {
                        type = "array",
                        minItems = facts.Count,
                        maxItems = facts.Count,
                        items = new
                        {
                            type = "object",
                            additionalProperties = false,
                            required = new[] { "reference", "kind" },
                            properties = new
                            {
                                reference = new { type = "string", @enum = facts.Select(x => x.Reference).ToArray() },
                                kind = new { type = "string", @enum = new[] { "resumo", "livre", "sem_lacunas" } }
                            }
                        }
                    }
                }
            };
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(config.Endpoint), "api/generate"))
            {
                Content = JsonContent.Create(new
                {
                    model = config.Model,
                    system = "Organize os fatos da agenda para leitura em português: priorize dias com mais atendimentos agendados; para lacunas, priorize as mais longas. Inclua cada referência exatamente uma vez e preserve seu kind. Retorne apenas o JSON do esquema, sem texto, ferramentas ou novos fatos.",
                    prompt = JsonSerializer.Serialize(facts, Json),
                    format = schema,
                    stream = false,
                    think = false,
                    keep_alive = "2m",
                    options = new { temperature = 0, num_predict = 2048, num_ctx = 8192 }
                })
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode) throw AgendaAssistantGrounding.Unavailable();
            await response.Content.LoadIntoBufferAsync(32_768, timeout.Token);
            using var envelope = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var root = envelope.RootElement;
            if (!root.TryGetProperty("done", out var done) || done.ValueKind != JsonValueKind.True ||
                !root.TryGetProperty("done_reason", out var reason) || reason.GetString() != "stop" ||
                !root.TryGetProperty("response", out var output) || output.ValueKind != JsonValueKind.String)
                throw AgendaAssistantGrounding.Invalid();
            var parsed = JsonSerializer.Deserialize<ModelResponse>(output.GetString()!, Json);
            if (parsed?.Selections is null || parsed.Selections.Any(x => x is null)) throw AgendaAssistantGrounding.Invalid();
            AgendaAssistantGrounding.Render(facts, parsed.Selections);
            success = true;
            return parsed.Selections;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw AgendaAssistantGrounding.Unavailable(); }
        catch (HttpRequestException) { throw AgendaAssistantGrounding.Unavailable(); }
        catch (JsonException) { throw AgendaAssistantGrounding.Invalid(); }
        catch (InvalidOperationException) { throw AgendaAssistantGrounding.Invalid(); }
        finally { logger.LogInformation("IA agenda local: sucesso {Success}, duração {ElapsedMs} ms", success, watch.ElapsedMilliseconds); }
    }
}
