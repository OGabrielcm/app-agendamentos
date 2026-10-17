using Agendamentos.Api.AI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/assistente"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgendaAssistantController(AgendaAssistantService assistant) : ControllerBase
{
    [HttpGet("status")]
    public object Status() => new { enabled = assistant.Enabled, mode = "local-readonly" };

    [HttpPost("minha-agenda")]
    public Task<AgendaAssistantResult> Query(AgendaAssistantInput input, CancellationToken ct)
    {
        return assistant.QueryAsync(AgendaAssistantCredential.FromPrincipal(User), input, ct);
    }
}
