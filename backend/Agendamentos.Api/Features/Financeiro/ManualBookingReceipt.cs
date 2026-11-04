using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public enum ManualReceiptReceiverKind { Personal, ProfessionalDirect, CompanyCash }
public enum ManualReceiptPaymentMethod { Pix, Credito, Debito, Dinheiro }

public sealed class ManualBookingReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CommandId { get; set; }
    public Guid ActorId { get; set; }
    public Guid BookingId { get; set; }
    public Guid? PersonalOwnerId { get; set; }
    public Guid? CompanyId { get; set; }
    public ManualReceiptReceiverKind ReceiverKind { get; set; }
    public Guid ReceiverUserId { get; set; }
    public required string ReceiverName { get; set; }
    public Guid? FinancialOwnerUserId { get; set; }
    public Guid OriginalProfessionalId { get; set; }
    public Guid CustomerId { get; set; }
    public required string CustomerName { get; set; }
    public Guid ServiceId { get; set; }
    public required string ServiceName { get; set; }
    public long PriceCents { get; set; }
    public string Currency { get; set; } = "BRL";
    public BookingFinancialState SnapshotState { get; set; }
    public Guid? FinancialTermsVersionId { get; set; }
    public DateTime ConfirmedAtUtc { get; set; }
    public ManualReceiptPaymentMethod? PaymentMethod { get; set; }
    public long DiscountCents { get; set; }
}

public sealed class ManualBookingReceiptConfiguration : IEntityTypeConfiguration<ManualBookingReceipt>
{
    public void Configure(EntityTypeBuilder<ManualBookingReceipt> entity)
    {
        entity.ToTable("ManualBookingReceipts", table =>
        {
            table.HasCheckConstraint("CK_ManualReceipt_Context", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_ManualReceipt_Receiver", "\"ReceiverUserId\" = \"ActorId\"");
            table.HasCheckConstraint("CK_ManualReceipt_Mode",
                "(\"ReceiverKind\" = 'Personal' AND \"CompanyId\" IS NULL AND \"PersonalOwnerId\" = \"ActorId\" AND \"OriginalProfessionalId\" = \"ActorId\" AND \"FinancialOwnerUserId\" = \"ActorId\" AND \"FinancialOwnerUserId\" IS NOT NULL AND \"SnapshotState\" = 'Personal' AND \"FinancialTermsVersionId\" IS NULL) OR " +
                "(\"ReceiverKind\" = 'ProfessionalDirect' AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"OriginalProfessionalId\" = \"ActorId\" AND \"FinancialOwnerUserId\" = \"ActorId\" AND \"FinancialOwnerUserId\" IS NOT NULL AND \"SnapshotState\" IN ('Known', 'Unknown')) OR " +
                "(\"ReceiverKind\" = 'CompanyCash' AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"FinancialOwnerUserId\" IS NULL AND \"SnapshotState\" IN ('Known', 'Unknown'))");
            table.HasCheckConstraint("CK_ManualReceipt_Price", $"\"PriceCents\" BETWEEN 1 AND {FinancialMonetaryTerms.MaximumCents} AND \"Currency\" = 'BRL'");
            table.HasCheckConstraint("CK_ManualReceipt_Discount", "\"DiscountCents\" >= 0 AND \"DiscountCents\" < \"PriceCents\"");
            table.HasCheckConstraint("CK_ManualReceipt_PaymentMethod",
                "\"PaymentMethod\" IS NULL OR \"PaymentMethod\" IN ('Pix', 'Credito', 'Debito', 'Dinheiro')");
            table.HasCheckConstraint("CK_ManualReceipt_KnownVersion", "\"SnapshotState\" <> 'Known' OR \"FinancialTermsVersionId\" IS NOT NULL");
            table.HasCheckConstraint("CK_ManualReceipt_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
            table.HasCheckConstraint("CK_ManualReceipt_Names", "length(btrim(\"CustomerName\")) > 0 AND length(btrim(\"ServiceName\")) > 0 AND length(btrim(\"ReceiverName\")) > 0");
        });
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.BookingId).IsUnique();
        entity.HasIndex(x => new { x.ActorId, x.CommandId }).IsUnique();
        entity.HasIndex(x => new { x.CompanyId, x.ConfirmedAtUtc });
        entity.HasIndex(x => new { x.FinancialOwnerUserId, x.ConfirmedAtUtc });
        entity.Property(x => x.ReceiverKind).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.SnapshotState).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.DiscountCents).HasDefaultValue(0L);
        entity.Property(x => x.Currency).HasMaxLength(3);
        entity.Property(x => x.CustomerName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.ServiceName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.ReceiverName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.ConfirmedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne<ContextBooking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<BookingFinancialSnapshot>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ReceiverUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.FinancialOwnerUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.OriginalProfessionalId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Empresa>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ContextCustomer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ContextService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<FinancialTermsVersion>().WithMany().HasForeignKey(x => x.FinancialTermsVersionId).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in entity.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
