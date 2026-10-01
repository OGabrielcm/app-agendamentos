using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.AI;

public enum AgendaAssistantIntent { ResumoAgenda, PeriodosLivres }
public sealed record AgendaAssistantCredential(Guid Actor, string SecurityStamp, bool CanManageUsers,
    Guid? SessionId, long? ExpiresAtUnixSeconds)
{
    public static AgendaAssistantCredential FromPrincipal(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actor) ||
            principal.FindFirstValue("sst") is not string stamp || string.IsNullOrEmpty(stamp))
            throw Unauthorized();
        Guid? session = null;
        if (principal.FindFirstValue("sid") is string sid)
        {
            if (!Guid.TryParse(sid, out var parsed)) throw Unauthorized();
            session = parsed;
        }
        long? expiry = null;
        if (principal.Identity?.AuthenticationType != BrowserSessions.Scheme)
        {
            if (!long.TryParse(principal.FindFirstValue("exp"), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var parsed)) throw Unauthorized();
            expiry = parsed;
        }
        else if (session is null) throw Unauthorized();
        return new(actor, stamp, principal.FindFirstValue("manageUsers") == "true", session, expiry);
    }

    public static BusinessException Unauthorized() => new(401, "NAO_AUTENTICADO", "Autenticação necessária.");
}
public sealed record AgendaAssistantInput([Required] AgendaAssistantIntent? Intent,
    [Required] DateOnly? From, [Required] DateOnly? To, TimeOnly? WindowStart = null,
    TimeOnly? WindowEnd = null, int? MinimumMinutes = null);
public sealed record AgendaAssistantFact(string Reference, string Kind, DateOnly Date,
    TimeOnly? Start = null, TimeOnly? End = null, int Scheduled = 0, int Completed = 0,
    int Cancelled = 0, int NoShow = 0);
public sealed record AgendaAssistantSelection(string Reference, string Kind);
public sealed record AgendaAssistantLine(string Reference, string Text);
public sealed record AgendaAssistantResult(string TimeZoneId, DateTimeOffset QueriedAt,
    string Intent, IReadOnlyList<AgendaAssistantFact> Facts,
    IReadOnlyList<AgendaAssistantLine> Lines);

public interface IAgendaAssistantModel
{
    Task<IReadOnlyList<AgendaAssistantSelection>> OrganizeAsync(
        IReadOnlyList<AgendaAssistantFact> facts, CancellationToken ct);
}

public static class AgendaAssistantGrounding
{
    public static IReadOnlyList<AgendaAssistantLine> Render(IReadOnlyList<AgendaAssistantFact> facts,
        IReadOnlyList<AgendaAssistantSelection> selections)
    {
        if (selections.Count != facts.Count || selections.Any(x => x is null || string.IsNullOrEmpty(x.Reference)) ||
            selections.Select(x => x.Reference).Distinct().Count() != facts.Count)
            throw Invalid();
        var byReference = facts.ToDictionary(x => x.Reference, StringComparer.Ordinal);
        var lines = new List<AgendaAssistantLine>();
        foreach (var selection in selections)
        {
            if (!byReference.TryGetValue(selection.Reference, out var fact) || selection.Kind != fact.Kind)
                throw Invalid();
            var text = fact.Kind switch
            {
                "resumo" => $"{fact.Date:dd/MM/yyyy}: {fact.Scheduled} agendados, {fact.Completed} concluídos, {fact.Cancelled} cancelados e {fact.NoShow} não comparecimentos.",
                "livre" => $"{fact.Date:dd/MM/yyyy}: lacuna para atuação particular das {fact.Start:HH:mm} às {fact.End:HH:mm}.",
                "sem_lacunas" => $"{fact.Date:dd/MM/yyyy}: nenhuma lacuna atende à janela e à duração mínima informadas.",
                _ => throw Invalid()
            };
            lines.Add(new(fact.Reference, text));
        }
        return lines;
    }

    public static BusinessException Invalid() => new(502, "IA_RESPOSTA_INVALIDA",
        "Não foi possível verificar a resposta da IA. Continue consultando a agenda.");
    public static BusinessException Unavailable() => new(503, "IA_INDISPONIVEL",
        "A IA local está indisponível. Continue consultando a agenda e tente novamente depois.");
}
