using Microsoft.AspNetCore.Identity;

namespace Agendamentos.Api.Entities;

public sealed class Usuario : IdentityUser<Guid>
{
    public required string Nome { get; set; }
    public PapelUsuario Papel { get; set; }
    public Guid? PrestadorId { get; set; }
    public bool AccessEnabled { get; set; } = true;
    public bool CanManageUsers { get; set; }
    public bool PendingInvitation { get; set; }
}
