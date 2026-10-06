using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public enum FinancialTermsNoticeKind { Proposed, Accepted, Declined, Revoked }

public sealed class FinancialTermsNotice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VersionId { get; set; }
    public FinancialTermsVersion Version { get; set; } = null!;
    public Guid RecipientId { get; set; }
    public FinancialTermsNoticeKind Kind { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

public sealed class FinancialTermsNoticeConfiguration : IEntityTypeConfiguration<FinancialTermsNotice>
{
    public void Configure(EntityTypeBuilder<FinancialTermsNotice> entity)
    {
        entity.ToTable("FinancialTermsNotices", table => table.HasCheckConstraint(
            "CK_FinancialTermsNotice_Kind", "\"Kind\" IN ('Proposed', 'Accepted', 'Declined', 'Revoked')"));
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.ReadAtUtc).HasColumnType("timestamp with time zone");
        entity.HasIndex(x => new { x.VersionId, x.RecipientId, x.Kind }).IsUnique();
        entity.HasIndex(x => new { x.RecipientId, x.CreatedAtUtc });
        entity.HasOne(x => x.Version).WithMany().HasForeignKey(x => x.VersionId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
