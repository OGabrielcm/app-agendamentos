using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Communications;

public enum NotificationKind
{
    Confirmation,
    SeriesConfirmation,
    Reminder24Hours,
    Reminder1Hour,
    Rescheduled,
    ChangeProposed,
    Cancelled
}

public enum NotificationStatus { Queued, Captured, Failed, Cancelled }

public sealed class NotificationJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? BookingId { get; set; }
    public ContextBooking? Booking { get; set; }
    public Guid? SeriesId { get; set; }
    public Guid? ProposalId { get; set; }
    public BookingChangeProposal? Proposal { get; set; }
    public Guid CustomerId { get; set; }
    public ContextCustomer Customer { get; set; } = null!;
    public Guid? PersonalOwnerId { get; set; }
    public Usuario? PersonalOwner { get; set; }
    public Guid? CompanyId { get; set; }
    public Empresa? Company { get; set; }
    public NotificationKind Kind { get; set; }
    public NotificationStatus Status { get; set; } = NotificationStatus.Queued;
    public required string RecipientEmail { get; set; }
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public DateTime DueAtUtc { get; set; }
    public DateTime NextAttemptAtUtc { get; set; }
    public DateTime? BookingStartsAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public int ManualRetryCount { get; set; }
    public string? FailureCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CapturedAtUtc { get; set; }
}

public sealed class LocalInboxEntry
{
    public Guid JobId { get; set; }
    public NotificationJob Job { get; set; } = null!;
    public DateTime CapturedAtUtc { get; set; }
}

public sealed class NotificationJobConfiguration : IEntityTypeConfiguration<NotificationJob>
{
    public void Configure(EntityTypeBuilder<NotificationJob> entity)
    {
        entity.ToTable("NotificationJobs", table =>
        {
            table.HasCheckConstraint("CK_NotificationJob_Owner",
                "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_NotificationJob_Source",
                "num_nonnulls(\"BookingId\", \"SeriesId\") = 1");
            table.HasCheckConstraint("CK_NotificationJob_BookingTime",
                "(\"BookingId\" IS NOT NULL AND \"BookingStartsAtUtc\" IS NOT NULL) OR (\"SeriesId\" IS NOT NULL AND \"BookingStartsAtUtc\" IS NULL)");
            table.HasCheckConstraint("CK_NotificationJob_Kind",
                "\"Kind\" IN ('Confirmation','SeriesConfirmation','Reminder24Hours','Reminder1Hour','Rescheduled','ChangeProposed','Cancelled')");
            table.HasCheckConstraint("CK_NotificationJob_Proposal",
                "(\"Kind\" = 'ChangeProposed' AND \"ProposalId\" IS NOT NULL) OR (\"Kind\" <> 'ChangeProposed' AND \"ProposalId\" IS NULL)");
            table.HasCheckConstraint("CK_NotificationJob_Status",
                "\"Status\" IN ('Queued','Captured','Failed','Cancelled')");
            table.HasCheckConstraint("CK_NotificationJob_Attempts",
                "\"AttemptCount\" >= 0 AND \"ManualRetryCount\" >= 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired().IsConcurrencyToken();
        entity.Property(x => x.RecipientEmail).HasMaxLength(256).IsRequired();
        entity.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Body).HasMaxLength(12000).IsRequired();
        entity.Property(x => x.FailureCode).HasMaxLength(60);
        entity.Property(x => x.DueAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.NextAttemptAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.BookingStartsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.CapturedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasIndex(x => new { x.Status, x.NextAttemptAtUtc });
        entity.HasIndex(x => new { x.PersonalOwnerId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.CompanyId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.BookingId, x.Status });
        entity.HasIndex(x => new { x.SeriesId, x.Status });
        entity.HasIndex(x => x.ProposalId);
        entity.HasIndex(x => new { x.CustomerId, x.Status });
        entity.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Proposal).WithMany().HasForeignKey(x => x.ProposalId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.PersonalOwner).WithMany().HasForeignKey(x => x.PersonalOwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LocalInboxEntryConfiguration : IEntityTypeConfiguration<LocalInboxEntry>
{
    public void Configure(EntityTypeBuilder<LocalInboxEntry> entity)
    {
        entity.ToTable("LocalInboxEntries");
        entity.HasKey(x => x.JobId);
        entity.Property(x => x.CapturedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne(x => x.Job).WithOne().HasForeignKey<LocalInboxEntry>(x => x.JobId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
