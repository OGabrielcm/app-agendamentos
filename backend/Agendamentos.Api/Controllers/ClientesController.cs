using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/clientes"), Authorize(Policy = "Atendente")]
public sealed class ClientesController(ICatalogService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ClienteDto>> Listar([FromQuery] bool? ativo, CancellationToken ct) => service.ClientesAsync(ativo, ct);
    [HttpGet("{id}/agendamentos")]
    public Task<ClienteHistoricoDto> Historico(Guid id, [FromQuery] bool proximos = true, [FromQuery] int pagina = 1, CancellationToken ct = default) =>
        service.CustomerHistoryAsync(id, proximos, pagina, ct);
    [HttpGet("{id}")]
    public Task<ClienteDto> Obter(Guid id, CancellationToken ct) => service.ClienteAsync(id, ct);
    [HttpPost]
    public async Task<IActionResult> Criar(ClienteInput input, CancellationToken ct)
    {
        var result = await service.SaveAsync(null, input, ct);
        return Created($"/api/clientes/{result.Id}", result);
    }
    [HttpPut("{id}")]
    public Task<ClienteDto> Atualizar(Guid id, ClienteInput input, CancellationToken ct) => service.SaveAsync(id, input, ct);
    [HttpDelete("{id}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(CadastroTipo.Cliente, id, ct);
        return NoContent();
    }
}
