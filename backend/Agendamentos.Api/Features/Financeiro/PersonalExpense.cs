using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public sealed class PersonalExpense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CommandId { get; set; }
    public Guid PersonalOwnerId { get; set; }
    public Guid CreatedById { get; set; }
    public long AmountCents { get; set; }
    public string Currency { get; set; } = "BRL";
    public DateOnly OccurrenceDate { get; set; }
    public required string Category { get; set; }
    public required string Description { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class PersonalExpensePayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CommandId { get; set; }
    public Guid ExpenseId { get; set; }
    public Guid PersonalOwnerId { get; set; }
    public Guid PaidById { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public DateOnly? PaidOn { get; set; }
}

public sealed class PersonalExpenseConfiguration : IEntityTypeConfiguration<PersonalExpense>
{
    public void Configure(EntityTypeBuilder<PersonalExpense> entity)
    {
        entity.ToTable("PersonalExpenses", table =>
        {
            table.HasCheckConstraint("CK_PersonalExpense_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PersonalOwnerId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
            table.HasCheckConstraint("CK_PersonalExpense_Author", "\"CreatedById\" = \"PersonalOwnerId\"");
            table.HasCheckConstraint("CK_PersonalExpense_Amount", $"\"AmountCents\" BETWEEN 1 AND {FinancialMonetaryTerms.MaximumCents} AND \"Currency\" = 'BRL'");
            table.HasCheckConstraint("CK_PersonalExpense_Text", "length(btrim(\"Category\")) > 0 AND length(btrim(\"Description\")) > 0");
            table.HasCheckConstraint("CK_PersonalExpense_OccurrenceDate", "\"OccurrenceDate\" BETWEEN DATE '2000-01-01' AND DATE '2099-12-31'");
        });
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.Id, x.PersonalOwnerId });
        entity.HasIndex(x => new { x.PersonalOwnerId, x.CommandId }).IsUnique();
        entity.HasIndex(x => new { x.PersonalOwnerId, x.OccurrenceDate, x.Id });
        entity.HasIndex(x => x.CreatedById);
        entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        entity.Property(x => x.OccurrenceDate).HasColumnType("date");
        entity.Property(x => x.Category).HasMaxLength(60).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(500).IsRequired();
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in entity.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}

public sealed class PersonalExpensePaymentConfiguration : IEntityTypeConfiguration<PersonalExpensePayment>
{
    public void Configure(EntityTypeBuilder<PersonalExpensePayment> entity)
    {
        entity.ToTable("PersonalExpensePayments", table =>
        {
            table.HasCheckConstraint("CK_PersonalExpensePayment_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"ExpenseId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PersonalOwnerId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
            table.HasCheckConstraint("CK_PersonalExpensePayment_Author", "\"PaidById\" = \"PersonalOwnerId\"");
            table.HasCheckConstraint("CK_PersonalExpensePayment_PaidOn", "\"PaidOn\" IS NULL OR \"PaidOn\" BETWEEN DATE '2000-01-01' AND DATE '2099-12-31'");
        });
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.ExpenseId).IsUnique();
        entity.HasIndex(x => new { x.PersonalOwnerId, x.CommandId }).IsUnique();
        entity.HasIndex(x => x.PaidById);
        entity.Property(x => x.PaidAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.PaidOn).HasColumnType("date");
        entity.HasOne<PersonalExpense>().WithMany().HasForeignKey(x => new { x.ExpenseId, x.PersonalOwnerId })
            .HasPrincipalKey(x => new { x.Id, x.PersonalOwnerId }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.PaidById).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in entity.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
