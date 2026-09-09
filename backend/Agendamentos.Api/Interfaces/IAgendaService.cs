using System.Security.Claims;
using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.Interfaces;

public interface IAgendaService
{
    Task<AgendaPeriodoDto> PeriodAsync(DateOnly start, DateOnly end, Guid? provider, ClaimsPrincipal user, CancellationToken ct);
    Task<AgendaDto> GetAsync(DateOnly date, Guid? provider, ClaimsPrincipal user, CancellationToken ct);
}
