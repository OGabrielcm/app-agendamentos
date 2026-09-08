using Agendamentos.Api.AI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/assistente"), Authorize(Policy = "Atendente")]
public sealed class AssistantController(AssistantService service, IOptions<AssistantOptions> options) : ControllerBase
{
    [HttpGet("status")]
    public object Status() => new { disponivel = options.Value.Enabled, modo = "local" };

    [HttpPost("interpretar"), EnableRateLimiting("assistant"), RequestSizeLimit(8192)]
    public Task<AssistantResult> Interpret(AssistantInput input, CancellationToken ct) => service.PrepareAsync(input, ct);
}
