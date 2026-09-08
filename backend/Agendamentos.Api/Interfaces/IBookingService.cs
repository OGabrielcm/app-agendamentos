using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.Interfaces;

public interface IBookingService
{
    Task<HorariosDto> AvailableAsync(Guid serviceId, DateOnly date, Guid? provider, Guid? rescheduleFrom, CancellationToken ct);
    Task<AgendamentoDto> GetAsync(Guid id, CancellationToken ct);
    Task<AgendamentoDto> CreateAsync(CriarAgendamentoInput input, CancellationToken ct);
    Task<AgendamentoDto> CancelAsync(Guid id, CancellationToken ct);
    Task<ReagendamentoDto> RescheduleAsync(Guid id, ReagendarInput input, CancellationToken ct);
    Task<AgendamentoDto> CompleteAsync(Guid id, CancellationToken ct);
}
