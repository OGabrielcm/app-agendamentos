using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/prestadores"), Authorize(Policy = "Atendente")]
public sealed class PrestadoresController(ICatalogService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PrestadorDto>> Listar([FromQuery] bool? ativo, CancellationToken ct) => service.PrestadoresAsync(ativo, ct);
    [HttpGet("{id}")]
    public Task<PrestadorDto> Obter(Guid id, CancellationToken ct) => service.PrestadorAsync(id, ct);
    [HttpPost]
    public async Task<IActionResult> Criar(PrestadorInput input, CancellationToken ct)
    {
        var result = await service.SaveAsync(null, input, ct);
        return CreatedAtAction(nameof(Obter), new { id = result.Id }, result);
    }
    [HttpPut("{id}")]
    public Task<PrestadorDto> Atualizar(Guid id, PrestadorInput input, CancellationToken ct) => service.SaveAsync(id, input, ct);
    [HttpDelete("{id}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(CadastroTipo.Prestador, id, ct);
        return NoContent();
    }
}
