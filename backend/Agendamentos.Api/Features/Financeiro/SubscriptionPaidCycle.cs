using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public enum PaidCycleOrigin { ApprovedPayment, SyntheticTest }

public sealed class SubscriptionPaidCycle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PersonalOwnerId { get; set; }
    public Guid? CompanyId { get; set; }
    public int? SpaceLimit { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public PaidCycleOrigin Origin { get; set; }
    public required string EvidenceReference { get; set; }
    public Guid? AnnulmentId { get; set; }
}

public sealed class SubscriptionPaidCycleConfiguration : IEntityTypeConfiguration<SubscriptionPaidCycle>
{
    public void Configure(EntityTypeBuilder<SubscriptionPaidCycle> entity)
    {
        entity.ToTable("SubscriptionPaidCycles", table =>
        {
            table.HasCheckConstraint("CK_PaidCycle_Context", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_PaidCycle_Period", "\"StartsAtUtc\" < \"EndsAtUtc\"");
            table.HasCheckConstraint("CK_PaidCycle_Capacity", "(\"PersonalOwnerId\" IS NOT NULL AND \"SpaceLimit\" IS NULL) OR (\"CompanyId\" IS NOT NULL AND \"SpaceLimit\" IN (5,10,20) AND \"SpaceLimit\" IS NOT NULL)");
            table.HasCheckConstraint("CK_PaidCycle_Origin", "\"Origin\" IN ('ApprovedPayment','SyntheticTest')");
            table.HasCheckConstraint("CK_PaidCycle_Evidence", "length(btrim(\"EvidenceReference\")) > 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.StartsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.EndsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.RecordedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.Origin).HasConversion<string>().HasMaxLength(30);
        entity.Property(x => x.EvidenceReference).HasMaxLength(150).IsRequired();
        foreach (var property in entity.Metadata.GetProperties().Where(x => !x.IsPrimaryKey()))
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.HasIndex(x => new { x.PersonalOwnerId, x.StartsAtUtc });
        entity.HasIndex(x => new { x.CompanyId, x.StartsAtUtc });
        entity.HasIndex(x => new { x.Origin, x.EvidenceReference }).IsUnique().HasFilter("\"AnnulmentId\" IS NULL");
        entity.HasQueryFilter(x => x.AnnulmentId == null);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Empresa>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
