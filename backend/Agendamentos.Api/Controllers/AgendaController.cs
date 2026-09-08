using Agendamentos.Api.DTOs;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/agendamentos"), Authorize(Policy = "Agenda")]
public sealed class AgendaController(IAgendaService service) : ControllerBase
{
    [HttpGet]
    public Task<AgendaDto> Listar([FromQuery, BindRequired] DateOnly data, [FromQuery] Guid? prestadorId, CancellationToken ct) =>
        service.GetAsync(data, prestadorId, User, ct);
}
