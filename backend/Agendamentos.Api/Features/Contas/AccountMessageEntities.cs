using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Accounts;

public enum AccountMessageKind { VerificacaoEmail, RecuperacaoSenha, SenhaAlterada, ConfirmacaoCadastro, AvisoCadastroExistente }
public enum AccountMessageStatus { Queued, Sending, Sent, Captured, Failed, Cancelled }
public enum AccountMessageOutcome { Reservada, Aceita, Capturada, Falhou, Ambigua, Substituida }

public sealed class AccountMessageJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AccountMessageKind Kind { get; set; }
    public AccountMessageStatus Status { get; set; } = AccountMessageStatus.Queued;
    public int AttemptCount { get; set; }
    public DateTime NextAttemptAtUtc { get; set; }
    public Guid? CurrentAttemptId { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public string? FailureCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
}

public sealed class AccountMessageAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public AccountMessageKind Kind { get; set; }
    public int Generation { get; set; }
    public Guid? AccountLinkId { get; set; }
    public AccountMessageOutcome Outcome { get; set; } = AccountMessageOutcome.Reservada;
    public string? ProviderMessageId { get; set; }
    public string? FailureCode { get; set; }
    public DateTime ReservedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
}

public sealed class AccountMessageCapture
{
    public Guid AttemptId { get; set; }
    public DateTime CapturedAtUtc { get; set; }
}

public sealed class AccountMessageJobConfiguration : IEntityTypeConfiguration<AccountMessageJob>
{
    public void Configure(EntityTypeBuilder<AccountMessageJob> entity)
    {
        entity.ToTable("AccountMessageJobs", table =>
        {
            table.HasCheckConstraint("CK_AccountMessageJob_Kind", "\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','SenhaAlterada','ConfirmacaoCadastro','AvisoCadastroExistente')");
            table.HasCheckConstraint("CK_AccountMessageJob_Status", "\"Status\" IN ('Queued','Sending','Sent','Captured','Failed','Cancelled')");
            table.HasCheckConstraint("CK_AccountMessageJob_Budget", "\"AttemptCount\" BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_AccountMessageJob_Lease", "(\"Status\" = 'Sending' AND \"CurrentAttemptId\" IS NOT NULL AND \"LeaseUntilUtc\" IS NOT NULL) OR (\"Status\" <> 'Sending' AND \"CurrentAttemptId\" IS NULL AND \"LeaseUntilUtc\" IS NULL)");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.FailureCode).HasMaxLength(60);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<AccountMessageAttempt>().WithMany().HasForeignKey(x => new { x.CurrentAttemptId, x.Id })
            .HasPrincipalKey(x => new { x.Id, x.JobId }).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(x => new { x.UserId, x.Kind }).IsUnique().HasFilter("\"Status\" = 'Queued'");
        entity.HasIndex(x => new { x.UserId, x.Kind, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.Status, x.NextAttemptAtUtc });
    }
}

public sealed class AccountMessageAttemptConfiguration : IEntityTypeConfiguration<AccountMessageAttempt>
{
    public void Configure(EntityTypeBuilder<AccountMessageAttempt> entity)
    {
        entity.ToTable("AccountMessageAttempts", table =>
        {
            table.HasCheckConstraint("CK_AccountMessageAttempt_Generation", "\"Generation\" BETWEEN 1 AND 3");
            table.HasCheckConstraint("CK_AccountMessageAttempt_Outcome", "\"Outcome\" IN ('Reservada','Aceita','Capturada','Falhou','Ambigua','Substituida')");
            table.HasCheckConstraint("CK_AccountMessageAttempt_LinkKind", "(\"Kind\" IN ('SenhaAlterada','AvisoCadastroExistente') AND \"AccountLinkId\" IS NULL) OR (\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','ConfirmacaoCadastro') AND \"AccountLinkId\" IS NOT NULL)");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(20);
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
        entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
        entity.Property(x => x.FailureCode).HasMaxLength(60);
        entity.HasIndex(x => new { x.JobId, x.Generation }).IsUnique();
        entity.HasIndex(x => x.AccountLinkId).IsUnique();
        entity.HasOne<AccountMessageJob>().WithMany().HasForeignKey(x => new { x.JobId, x.Kind })
            .HasPrincipalKey(x => new { x.Id, x.Kind }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<AccountLink>().WithMany().HasForeignKey(x => x.AccountLinkId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AccountMessageCaptureConfiguration : IEntityTypeConfiguration<AccountMessageCapture>
{
    public void Configure(EntityTypeBuilder<AccountMessageCapture> entity)
    {
        entity.ToTable("AccountMessageCaptures");
        entity.HasKey(x => x.AttemptId);
        entity.HasOne<AccountMessageAttempt>().WithMany().HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Restrict);
    }
}
