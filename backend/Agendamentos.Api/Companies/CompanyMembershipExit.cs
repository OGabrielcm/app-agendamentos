using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Companies;

public enum MembershipExitStatus { Pending, Approved, Declined, Completed }

public sealed class MembershipExitRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MembershipId { get; set; }
    public VinculoEmpresa Membership { get; set; } = null!;
    public DateOnly DesiredExitDate { get; set; }
    public MembershipExitStatus Status { get; set; } = MembershipExitStatus.Pending;
    public DateTime RequestedAtUtc { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public Guid? DecidedById { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class MembershipExitRequestConfiguration : IEntityTypeConfiguration<MembershipExitRequest>
{
    public void Configure(EntityTypeBuilder<MembershipExitRequest> entity)
    {
        entity.ToTable("SolicitacoesSaidaVinculo", table => table.HasCheckConstraint(
            "CK_SaidaVinculo_Estado",
            "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL AND \"CompletedAtUtc\" IS NULL) OR " +
            "(\"Status\" IN ('Approved', 'Declined') AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"CompletedAtUtc\" IS NULL) OR " +
            "(\"Status\" = 'Completed' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"CompletedAtUtc\" IS NOT NULL)"));
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.RequestedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.DecidedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.CompletedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasIndex(x => x.MembershipId).IsUnique()
            .HasFilter("\"Status\" IN ('Pending', 'Approved')");
        entity.HasOne(x => x.Membership).WithMany().HasForeignKey(x => x.MembershipId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Agendamentos.Api.Models.Usuario>().WithMany().HasForeignKey(x => x.DecidedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
