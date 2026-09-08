using System.Security.Claims;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;

namespace Agendamentos.Api.Services;

public sealed class AgendaService(IUnitOfWork unit, AgendaClock clock) : IAgendaService
{
    public Task<AgendaDto> GetAsync(DateOnly date, Guid? provider, ClaimsPrincipal user, CancellationToken ct) => unit.ReadAsync(async (r, c) =>
    {
        if (user.Identity?.IsAuthenticated != true) throw BusinessException.Forbidden();
        if (user.IsInRole("Prestador"))
        {
            if (!Guid.TryParse(user.FindFirstValue("prestadorId"), out var own) || provider.HasValue && provider != own || await r.FindAsync<Prestador>(own, c) is null)
                throw BusinessException.Forbidden();
            provider = own;
        }
        else if (!user.IsInRole("Atendente")) throw BusinessException.Forbidden();
        return new AgendaDto(date, clock.ZoneId, await r.AgendaAsync(date, provider, null, c));
    }, ct);
}
