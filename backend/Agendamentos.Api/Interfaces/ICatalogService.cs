using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;

namespace Agendamentos.Api.Interfaces;

public interface ICatalogService
{
    Task<IReadOnlyList<PrestadorDto>> PrestadoresAsync(bool? ativo, CancellationToken ct);
    Task<IReadOnlyList<ClienteDto>> ClientesAsync(bool? ativo, CancellationToken ct);
    Task<IReadOnlyList<ServicoDto>> ServicosAsync(bool? ativo, CancellationToken ct);
    Task<PrestadorDto> PrestadorAsync(Guid id, CancellationToken ct);
    Task<ClienteHistoricoDto> CustomerHistoryAsync(Guid id, bool upcoming, int page, CancellationToken ct);
    Task<ClienteDto> ClienteAsync(Guid id, CancellationToken ct);
    Task<ServicoDto> ServicoAsync(Guid id, CancellationToken ct);
    Task<PrestadorDto> SaveAsync(Guid? id, PrestadorInput input, CancellationToken ct);
    Task<ClienteDto> SaveAsync(Guid? id, ClienteInput input, CancellationToken ct);
    Task<ServicoDto> SaveAsync(Guid? id, ServicoInput input, CancellationToken ct);
    Task DeleteAsync(CadastroTipo type, Guid id, CancellationToken ct);
    Task<IReadOnlyList<DisponibilidadeDto>> WindowsAsync(Guid id, CancellationToken ct);
    Task<DisponibilidadeResult> SaveWindowAsync(Guid id, DiaSemana day, DisponibilidadeInput input, CancellationToken ct);
}
