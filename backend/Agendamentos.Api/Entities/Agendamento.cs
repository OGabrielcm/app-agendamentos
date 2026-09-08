namespace Agendamentos.Api.Entities;

public sealed class Agendamento
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClienteId { get; set; }
    public Guid ServicoId { get; set; }
    public Guid? PrestadorId { get; set; }
    public DateOnly Data { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFim { get; set; }
    public StatusAgendamento Status { get; set; } = StatusAgendamento.Agendado;
}
