namespace Agendamentos.Api.Entities;

public interface ICadastro
{
    Guid Id { get; set; }
    string Nome { get; set; }
    bool Ativo { get; set; }
}
public enum CadastroTipo { Cliente, Prestador, Servico }
