using Agendamentos.Api.Models;
using Agendamentos.Api.Companies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Accounts;

public sealed class BrowserSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Usuario User { get; set; } = null!;
    public required string TokenHash { get; set; }
    public required string SecurityStamp { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
public sealed class AccountLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Usuario User { get; set; } = null!;
    public Guid? CompanyInvitationId { get; set; }
    public required string TokenHash { get; set; }
    public required string SecurityStamp { get; set; }
    public required string Purpose { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
public sealed class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ActorId { get; set; }
    public Guid? EmpresaId { get; set; }
    public required string Action { get; set; }
    public string? Reason { get; set; }
    public Guid? ResourceId { get; set; }
    public DateTime OccurredAt { get; set; }
}
public sealed class BrowserSessionConfiguration : IEntityTypeConfiguration<BrowserSession>
{
    public void Configure(EntityTypeBuilder<BrowserSession> entity)
    {
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TokenHash).HasMaxLength(64);
        entity.Property(x => x.SecurityStamp).HasMaxLength(256);
        entity.HasIndex(x => x.TokenHash).IsUnique();
        entity.HasIndex(x => x.ExpiresAt);
        entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class AccountLinkConfiguration : IEntityTypeConfiguration<AccountLink>
{
    public void Configure(EntityTypeBuilder<AccountLink> entity)
    {
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TokenHash).HasMaxLength(64);
        entity.Property(x => x.SecurityStamp).HasMaxLength(256);
        entity.Property(x => x.Purpose).HasMaxLength(20);
        entity.HasIndex(x => x.TokenHash).IsUnique();
        entity.HasIndex(x => x.ExpiresAt);
        entity.HasIndex(x => x.CompanyInvitationId);
        entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.CompanyInvitationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> entity)
    {
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Action).HasMaxLength(80);
        entity.Property(x => x.Reason).HasMaxLength(500);
        entity.HasIndex(x => x.OccurredAt);
        entity.HasIndex(x => x.ResourceId);
        entity.HasIndex(x => new { x.EmpresaId, x.OccurredAt });
    }
}
