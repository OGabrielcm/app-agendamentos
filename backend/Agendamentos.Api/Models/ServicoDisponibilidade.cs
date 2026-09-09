namespace Agendamentos.Api.Models;

public sealed class ServicoDisponibilidade
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ServicoId { get; set; }
    public DiaSemana DiaSemana { get; set; }
    public TimeOnly HorarioAbertura { get; set; }
    public TimeOnly HorarioFechamento { get; set; }
    public bool Ativo { get; set; } = true;
}
