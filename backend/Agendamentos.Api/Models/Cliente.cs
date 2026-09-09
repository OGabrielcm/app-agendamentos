namespace Agendamentos.Api.Models;

public sealed class Cliente : ICadastro
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Nome { get; set; }
    public required string Telefone { get; set; }
    public bool Ativo { get; set; } = true;
}
