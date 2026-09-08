namespace Agendamentos.Api.Entities;

public sealed class Servico : ICadastro
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Nome { get; set; }
    public int DuracaoMinutos { get; set; }
    public decimal? Preco { get; set; }
    public bool RequerPrestador { get; set; }
    public bool Ativo { get; set; } = true;
}
