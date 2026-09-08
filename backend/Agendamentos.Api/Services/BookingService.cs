using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;

namespace Agendamentos.Api.Services;

public sealed class BookingService(IUnitOfWork unit, AgendaClock clock) : IBookingService
{
    public Task<HorariosDto> AvailableAsync(Guid serviceId, DateOnly date, Guid? provider, Guid? rescheduleFrom, CancellationToken ct) =>
        unit.ReadAsync(async (r, c) =>
        {
            var service = await Required<Servico>(r, serviceId, c);
            await Provider(r, service, provider, c);
            if (rescheduleFrom.HasValue)
            {
                var original = await Required<Agendamento>(r, rescheduleFrom.Value, c);
                if (original.ServicoId != serviceId) throw BusinessException.Invalid();
                RequireScheduled(original);
            }
            var window = (await r.WindowsAsync(serviceId, c)).SingleOrDefault(x => (int)x.DiaSemana == (int)date.DayOfWeek);
            IReadOnlyList<SlotDto> slots = [];
            if (service.Ativo && window is { Ativo: true })
                slots = AvailabilityCalculator.Calculate(date, window.HorarioAbertura, window.HorarioFechamento,
                    service.DuracaoMinutos, clock.LocalNow, clock.Zone, await r.BusyAsync(date, provider, rescheduleFrom, c));
            return new HorariosDto(service.Id, date, provider, clock.ZoneId, slots);
        }, ct);

    public Task<AgendamentoDto> GetAsync(Guid id, CancellationToken ct) => unit.ReadAsync((r, c) => Response(r, id, c), ct);
    public Task<AgendamentoDto> CreateAsync(CriarAgendamentoInput input, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        if (input.ClienteId is null || input.ServicoId is null || input.Data is null || input.HoraInicio is null) throw BusinessException.Invalid();
        var prepared = await Prepare(r, input.ClienteId.Value, input.ServicoId.Value, input.PrestadorId, input.Data.Value, input.HoraInicio.Value, null, clock.LocalNow, c);
        r.Add(prepared.Entity);
        return prepared.Response;
    }, ct);

    public Task<AgendamentoDto> CancelAsync(Guid id, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        var booking = await Required<Agendamento>(r, id, c);
        if (booking.Status == StatusAgendamento.Concluido) throw Transition();
        booking.Status = StatusAgendamento.Cancelado;
        return (await Response(r, id, c)) with { Status = booking.Status };
    }, ct);

    public Task<ReagendamentoDto> RescheduleAsync(Guid id, ReagendarInput input, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        if (input.Data is null || input.HoraInicio is null) throw BusinessException.Invalid();
        var original = await Required<Agendamento>(r, id, c);
        RequireScheduled(original);
        var prepared = await Prepare(r, original.ClienteId, original.ServicoId, input.PrestadorId, input.Data.Value, input.HoraInicio.Value, id, clock.LocalNow, c);
        original.Status = StatusAgendamento.Cancelado;
        // Libera o próprio intervalo para a constraint imediata; rollback ainda restaura tudo.
        await r.FlushAsync(c);
        r.Add(prepared.Entity);
        return new ReagendamentoDto(id, prepared.Response);
    }, ct);

    public Task<AgendamentoDto> CompleteAsync(Guid id, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        var booking = await Required<Agendamento>(r, id, c);
        if (booking.Status == StatusAgendamento.Cancelado) throw Transition();
        if (booking.Status != StatusAgendamento.Concluido && clock.LocalNow <= booking.Data.ToDateTime(booking.HoraFim))
            throw new BusinessException(409, "ATENDIMENTO_NAO_TERMINADO", "O atendimento só pode ser concluído após o horário final.");
        booking.Status = StatusAgendamento.Concluido;
        return (await Response(r, id, c)) with { Status = booking.Status };
    }, ct);

    private async Task<Prepared> Prepare(IRepository r, Guid customerId, Guid serviceId, Guid? providerId, DateOnly date,
        TimeOnly start, Guid? ignore, DateTime now, CancellationToken ct)
    {
        var customer = await Required<Cliente>(r, customerId, ct);
        var service = await Required<Servico>(r, serviceId, ct);
        var provider = await Provider(r, service, providerId, ct);
        if (!customer.Ativo || !service.Ativo) throw Inactive();
        var window = (await r.WindowsAsync(serviceId, ct)).SingleOrDefault(x => (int)x.DiaSemana == (int)date.DayOfWeek);
        var slot = window is { Ativo: true }
            ? AvailabilityCalculator.Candidate(date, start, window.HorarioAbertura, window.HorarioFechamento, service.DuracaoMinutos, now, clock.Zone)
            : null;
        if (slot is null) throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha um horário futuro válido na disponibilidade do serviço.");
        if ((await r.BusyAsync(date, providerId, ignore, ct)).Any(other => AvailabilityCalculator.Overlaps(slot, other)))
            throw new BusinessException(409, "HORARIO_INDISPONIVEL", "Horário indisponível para esta agenda.");
        var entity = new Agendamento
        {
            ClienteId = customerId,
            ServicoId = serviceId,
            PrestadorId = providerId,
            Data = date,
            HoraInicio = slot.HoraInicio,
            HoraFim = slot.HoraFim,
            Status = StatusAgendamento.Agendado
        };
        return new(entity, new(entity.Id, customer.Id, customer.Nome, customer.Telefone, service.Id, service.Nome,
            providerId, provider?.Nome, date, entity.HoraInicio, entity.HoraFim, entity.Status));
    }
    private static async Task<Prestador?> Provider(IRepository r, Servico service, Guid? id, CancellationToken ct)
    {
        if (!service.RequerPrestador)
        {
            if (id.HasValue) throw new BusinessException(400, "PRESTADOR_NAO_PERMITIDO", "Este serviço não recebe vínculo de prestador.");
            return null;
        }
        if (!id.HasValue) throw new BusinessException(400, "PRESTADOR_OBRIGATORIO", "Selecione um prestador para este serviço.");
        var provider = await Required<Prestador>(r, id.Value, ct);
        if (!provider.Ativo) throw Inactive();
        return provider;
    }
    private static async Task<T> Required<T>(IRepository r, Guid id, CancellationToken ct) where T : class => await r.FindAsync<T>(id, ct) ?? throw BusinessException.NotFound();
    private static async Task<AgendamentoDto> Response(IRepository r, Guid id, CancellationToken ct) =>
        (await r.AgendaAsync(null, null, [id], ct)).SingleOrDefault() ?? throw BusinessException.NotFound();
    private static void RequireScheduled(Agendamento booking) { if (booking.Status != StatusAgendamento.Agendado) throw Transition(); }
    private static BusinessException Transition() => new(409, "TRANSICAO_INVALIDA", "Esta ação não é permitida para o estado atual do agendamento.");
    private static BusinessException Inactive() => new(409, "CADASTRO_INATIVO", "O cadastro selecionado está inativo.");
    private sealed record Prepared(Agendamento Entity, AgendamentoDto Response);
}
