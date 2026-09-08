using Agendamentos.Api.DTOs;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/agendamentos"), Authorize(Policy = "Atendente")]
public sealed class AgendamentosController(IBookingService service) : ControllerBase
{
    [HttpGet("{id}")]
    public Task<AgendamentoDto> Obter(Guid id, CancellationToken ct) => service.GetAsync(id, ct);
    [HttpPost]
    public async Task<IActionResult> Criar(CriarAgendamentoInput input, CancellationToken ct)
    {
        var result = await service.CreateAsync(input, ct);
        return CreatedAtAction(nameof(Obter), new { id = result.Id }, result);
    }
    [HttpPut("{id}/cancelar")]
    public Task<AgendamentoDto> Cancelar(Guid id, CancellationToken ct) => service.CancelAsync(id, ct);
    [HttpPut("{id}/reagendar")]
    public Task<ReagendamentoDto> Reagendar(Guid id, ReagendarInput input, CancellationToken ct) => service.RescheduleAsync(id, input, ct);
    [HttpPut("{id}/concluir")]
    public Task<AgendamentoDto> Concluir(Guid id, CancellationToken ct) => service.CompleteAsync(id, ct);
}
