using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Companies;

public enum InvitationStatus { Pending, Accepted, Declined, Revoked, Superseded }

public sealed class CompanyInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Empresa Company { get; set; } = null!;
    public Guid InviteeId { get; set; }
    public Usuario Invitee { get; set; } = null!;
    public PapelVinculo Role { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public Guid? ReplacesInvitationId { get; set; }
    public CompanyInvitation? ReplacedInvitation { get; set; }
    public List<ContractedPeriod> Periods { get; set; } = [];
}

public sealed class ContractedPeriod
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitationId { get; set; }
    public CompanyInvitation Invitation { get; set; } = null!;
    public Guid SpaceId { get; set; }
    public EspacoEmpresa Space { get; set; } = null!;
    // DayOfWeek uses Sunday=0 through Saturday=6.
    public int DayOfWeek { get; set; }
    public TimeOnly StartsAt { get; set; }
    public TimeOnly EndsAt { get; set; }
}

public sealed class CompanyInvitationConfiguration : IEntityTypeConfiguration<CompanyInvitation>
{
    public void Configure(EntityTypeBuilder<CompanyInvitation> entity)
    {
        entity.ToTable("ConvitesEmpresa", table => table.HasCheckConstraint("CK_ConviteEmpresa_Validade", "\"CreatedAtUtc\" < \"ExpiresAtUtc\""));
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.ExpiresAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.ResolvedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasIndex(x => new { x.CompanyId, x.InviteeId, x.Status });
        entity.HasIndex(x => x.ReplacesInvitationId);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Invitee).WithMany().HasForeignKey(x => x.InviteeId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.ReplacedInvitation).WithMany().HasForeignKey(x => x.ReplacesInvitationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ContractedPeriodConfiguration : IEntityTypeConfiguration<ContractedPeriod>
{
    public void Configure(EntityTypeBuilder<ContractedPeriod> entity)
    {
        entity.ToTable("PeriodosContratados", table =>
        {
            table.HasCheckConstraint("CK_PeriodoContratado_Dia", "\"DayOfWeek\" BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_PeriodoContratado_Horas", "\"StartsAt\" < \"EndsAt\"");
        });
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.SpaceId, x.DayOfWeek, x.StartsAt });
        entity.HasOne(x => x.Invitation).WithMany(x => x.Periods).HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(x => x.Space).WithMany().HasForeignKey(x => x.SpaceId).OnDelete(DeleteBehavior.Restrict);
    }
}
