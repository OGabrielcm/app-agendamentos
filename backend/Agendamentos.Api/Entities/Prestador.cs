namespace Agendamentos.Api.Entities;

public sealed class Prestador : ICadastro
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Nome { get; set; }
    public bool Ativo { get; set; } = true;
}
