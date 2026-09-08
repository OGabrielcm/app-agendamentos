using System.Security.Claims;
using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.Interfaces;

public interface IAgendaService
{
    Task<AgendaDto> GetAsync(DateOnly date, Guid? provider, ClaimsPrincipal user, CancellationToken ct);
}
