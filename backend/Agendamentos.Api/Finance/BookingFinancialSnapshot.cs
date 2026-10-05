using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public enum BookingFinancialState { Known, Unknown, Personal }

public sealed class BookingFinancialSnapshot
{
    public Guid BookingId { get; set; }
    public ContextBooking Booking { get; set; } = null!;
    public BookingFinancialState State { get; set; }
    public DateOnly OriginalServiceDate { get; set; }
    public long PriceCents { get; set; }
    public Guid? PersonalOwnerId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid OriginalProfessionalId { get; set; }
    public Guid? MembershipId { get; set; }
    public Guid? AgreementInvitationId { get; set; }
    public Guid? FinancialTermsVersionId { get; set; }
    public int? FinancialTermsVersionNumber { get; set; }
    public DateOnly? FinancialTermsEffectiveFrom { get; set; }
    public bool? RequiresAbsenceApproval { get; set; }
    public string? Currency { get; set; }
    public long? RentCents { get; set; }
    public FinancialPeriod? RentPeriod { get; set; }
    public decimal? CommissionPercent { get; set; }
    public FinancialCommissionBasis? CommissionBasis { get; set; }
    public FinancialPeriod? SettlementPeriod { get; set; }
    public Guid CapturedById { get; set; }
    public DateTime CapturedAtUtc { get; set; }
}

public sealed class BookingFinancialSnapshotConfiguration : IEntityTypeConfiguration<BookingFinancialSnapshot>
{
    public void Configure(EntityTypeBuilder<BookingFinancialSnapshot> entity)
    {
        entity.ToTable("BookingFinancialSnapshots", table =>
        {
            table.HasCheckConstraint("CK_BookingFinancialSnapshot_Context",
                "(\"State\" = 'Personal' AND \"PersonalOwnerId\" IS NOT NULL AND \"CompanyId\" IS NULL AND " +
                "\"OriginalProfessionalId\" = \"PersonalOwnerId\" AND \"MembershipId\" IS NULL AND \"AgreementInvitationId\" IS NULL AND \"FinancialTermsVersionId\" IS NULL) OR " +
                "(\"State\" IN ('Known', 'Unknown') AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"MembershipId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_BookingFinancialSnapshot_Price",
                $"\"PriceCents\" BETWEEN 0 AND {FinancialMonetaryTerms.MaximumCents}");
            table.HasCheckConstraint("CK_BookingFinancialSnapshot_Version",
                "(\"FinancialTermsVersionId\" IS NULL AND \"FinancialTermsVersionNumber\" IS NULL AND \"FinancialTermsEffectiveFrom\" IS NULL AND \"RequiresAbsenceApproval\" IS NULL) OR " +
                "(\"FinancialTermsVersionId\" IS NOT NULL AND \"FinancialTermsVersionNumber\" IS NOT NULL AND \"FinancialTermsVersionNumber\" > 0 AND \"FinancialTermsEffectiveFrom\" IS NOT NULL AND " +
                "\"FinancialTermsEffectiveFrom\" <= \"OriginalServiceDate\" AND \"RequiresAbsenceApproval\" IS NOT NULL AND \"AgreementInvitationId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_BookingFinancialSnapshot_State",
                "(\"State\" = 'Known' AND \"FinancialTermsVersionId\" IS NOT NULL AND \"Currency\" IS NOT NULL) OR " +
                "(\"State\" IN ('Unknown', 'Personal') AND \"Currency\" IS NULL)");
            table.HasCheckConstraint("CK_BookingFinancialSnapshot_Money", FinancialMonetaryTerms.CheckSql);
        });
        entity.HasKey(x => x.BookingId);
        entity.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.Currency).HasMaxLength(3);
        entity.Property(x => x.RentPeriod).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.CommissionPercent).HasColumnType("numeric");
        entity.Property(x => x.CommissionBasis).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.SettlementPeriod).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.CapturedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne(x => x.Booking).WithOne().HasForeignKey<BookingFinancialSnapshot>(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Empresa>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.OriginalProfessionalId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<VinculoEmpresa>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.AgreementInvitationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<FinancialTermsVersion>().WithMany().HasForeignKey(x => x.FinancialTermsVersionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CapturedById).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in entity.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
