using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalAgendaController(WorkingHoursService workingHours, PersonalTimeBlockService blocks) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();

    [HttpGet("horario-atendimento")]
    public Task<WorkingHoursDto> WorkingHours(CancellationToken ct) => workingHours.GetAsync(Actor, ct);

    [HttpPut("horario-atendimento")]
    public Task<WorkingHoursDto> SetWorkingHours(UpdateWorkingHoursInput input, CancellationToken ct) =>
        workingHours.UpdateAsync(Actor, input, ct);

    [HttpGet("bloqueios")]
    public Task<IReadOnlyList<TimeBlockDto>> Blocks([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        blocks.ListAsync(Actor, from, to, ct);

    [HttpPost("bloqueios")]
    public async Task<IActionResult> CreateBlock(CreateTimeBlockInput input, CancellationToken ct)
    {
        var result = await blocks.CreateAsync(Actor, input, ct);
        return Created($"/api/v2/particular/bloqueios/{result.Id}", result);
    }

    [HttpDelete("bloqueios/{id:guid}")]
    public async Task<IActionResult> DeleteBlock(Guid id, CancellationToken ct)
    {
        await blocks.DeleteAsync(Actor, id, ct);
        return NoContent();
    }
}
