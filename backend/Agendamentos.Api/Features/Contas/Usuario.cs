using Microsoft.AspNetCore.Identity;

namespace Agendamentos.Api.Models;

public sealed class Usuario : IdentityUser<Guid>
{
    public required string Nome { get; set; }
    public bool AccessEnabled { get; set; } = true;
    public bool CanManageUsers { get; set; }
    public bool PendingInvitation { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool PendingSignup { get; set; }
    public DateTime? SignupRequestedAtUtc { get; set; }
    public DateTime? SignupCreatedAtUtc { get; set; }
    public string? PrivacyNoticeVersion { get; set; }
    public DateTime? PrivacyAcceptedAtUtc { get; set; }
}
