using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/servicos/{id}/disponibilidades"), Authorize(Policy = "Atendente")]
public sealed class DisponibilidadesController(ICatalogService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<DisponibilidadeDto>> Listar(Guid id, CancellationToken ct) => service.WindowsAsync(id, ct);
    [HttpPut("{diaSemana}")]
    public Task<DisponibilidadeResult> Salvar(Guid id, string diaSemana, DisponibilidadeInput input, CancellationToken ct)
    {
        if (!Enum.TryParse<DiaSemana>(diaSemana, out var day) || !Enum.IsDefined(day) || day.ToString() != diaSemana)
            throw BusinessException.Invalid();
        return service.SaveWindowAsync(id, day, input, ct);
    }
}
