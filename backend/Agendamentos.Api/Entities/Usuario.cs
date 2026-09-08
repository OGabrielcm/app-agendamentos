using Microsoft.AspNetCore.Identity;

namespace Agendamentos.Api.Entities;

public sealed class Usuario : IdentityUser<Guid>
{
    public required string Nome { get; set; }
    public PapelUsuario Papel { get; set; }
    public Guid? PrestadorId { get; set; }
}
