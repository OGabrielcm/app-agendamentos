using Agendamentos.Api.DTOs;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/servicos/{id}/horarios-disponiveis"), Authorize(Policy = "Atendente")]
public sealed class HorariosController(IBookingService service) : ControllerBase
{
    [HttpGet]
    public Task<HorariosDto> Listar(Guid id, [FromQuery, BindRequired] DateOnly data, [FromQuery] Guid? prestadorId,
        [FromQuery] Guid? reagendamentoDe, CancellationToken ct) => service.AvailableAsync(id, data, prestadorId, reagendamentoDe, ct);
}
