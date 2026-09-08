using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/servicos"), Authorize(Policy = "Atendente")]
public sealed class ServicosController(ICatalogService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ServicoDto>> Listar([FromQuery] bool? ativo, CancellationToken ct) => service.ServicosAsync(ativo, ct);
    [HttpGet("{id}")]
    public Task<ServicoDto> Obter(Guid id, CancellationToken ct) => service.ServicoAsync(id, ct);
    [HttpPost]
    public async Task<IActionResult> Criar(ServicoInput input, CancellationToken ct)
    {
        var result = await service.SaveAsync(null, input, ct);
        return CreatedAtAction(nameof(Obter), new { id = result.Id }, result);
    }
    [HttpPut("{id}")]
    public Task<ServicoDto> Atualizar(Guid id, ServicoInput input, CancellationToken ct) => service.SaveAsync(id, input, ct);
    [HttpDelete("{id}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(CadastroTipo.Servico, id, ct);
        return NoContent();
    }
}
