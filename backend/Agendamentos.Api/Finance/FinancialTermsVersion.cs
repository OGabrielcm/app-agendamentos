using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public enum FinancialTermsStatus { Pending, Accepted, Declined, Revoked }

public sealed class FinancialTermsVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MembershipId { get; set; }
    public VinculoEmpresa Membership { get; set; } = null!;
    public Guid AgreementInvitationId { get; set; }
    public int VersionNumber { get; set; }
    public bool RequiresAbsenceApproval { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public Guid ProposedById { get; set; }
    public DateTime ProposedAtUtc { get; set; }
    public FinancialTermsStatus Status { get; set; } = FinancialTermsStatus.Pending;
    public Guid? DecidedById { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
}

public sealed class FinancialTermsVersionConfiguration : IEntityTypeConfiguration<FinancialTermsVersion>
{
    public void Configure(EntityTypeBuilder<FinancialTermsVersion> entity)
    {
        entity.ToTable("FinancialTermsVersions", table =>
        {
            table.HasCheckConstraint("CK_FinancialTermsVersion_Number", "\"VersionNumber\" > 0");
            table.HasCheckConstraint("CK_FinancialTermsVersion_Decision",
                "(\"Status\" = 'Pending' AND \"DecidedById\" IS NULL AND \"DecidedAtUtc\" IS NULL) OR " +
                "(\"Status\" IN ('Accepted', 'Declined', 'Revoked') AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" IS NOT NULL)");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.ProposedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.DecidedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.MembershipId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.Property(x => x.AgreementInvitationId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.Property(x => x.VersionNumber).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.Property(x => x.RequiresAbsenceApproval).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.Property(x => x.EffectiveFrom).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.Property(x => x.ProposedById).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.Property(x => x.ProposedAtUtc).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.HasIndex(x => new { x.MembershipId, x.VersionNumber }).IsUnique();
        entity.HasIndex(x => new { x.MembershipId, x.AgreementInvitationId }).IsUnique()
            .HasFilter("\"Status\" = 'Pending'");
        entity.HasIndex(x => new { x.MembershipId, x.AgreementInvitationId, x.EffectiveFrom }).IsUnique()
            .HasFilter("\"Status\" = 'Accepted'");
        entity.HasOne(x => x.Membership).WithMany().HasForeignKey(x => x.MembershipId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.AgreementInvitationId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ProposedById)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.DecidedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
