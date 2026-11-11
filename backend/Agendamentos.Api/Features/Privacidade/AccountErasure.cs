using System.Text.Json.Serialization;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Privacy;

/// <summary>Registro mínimo e imutável de um pedido de exclusão atendido (aviso de privacidade 1.0, §6).</summary>
public sealed class AccountErasureRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid ActorId { get; set; }
    public Guid CommandId { get; set; }
    public required string PayloadHash { get; set; }
    public DateOnly RequestedOn { get; set; }
    public DateTime CompletedAtUtc { get; set; }
    public required string RequesterEmail { get; set; }
    public string? DelayReason { get; set; }
    public required string Summary { get; set; }
}

public sealed class AccountErasureRecordConfiguration : IEntityTypeConfiguration<AccountErasureRecord>
{
    public void Configure(EntityTypeBuilder<AccountErasureRecord> entity)
    {
        entity.ToTable("AccountErasureRecords", table =>
        {
            table.HasCheckConstraint("CK_AccountErasureRecord_Identity",
                "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"UserId\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000' AND \"UserId\" <> \"ActorId\"");
            table.HasCheckConstraint("CK_AccountErasureRecord_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint("CK_AccountErasureRecord_Email", "length(\"RequesterEmail\") BETWEEN 3 AND 256");
            table.HasCheckConstraint("CK_AccountErasureRecord_DelayReason",
                "\"DelayReason\" IS NULL OR (\"DelayReason\" = btrim(\"DelayReason\") AND length(\"DelayReason\") BETWEEN 10 AND 500)");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
        entity.Property(x => x.RequesterEmail).HasMaxLength(256).IsRequired();
        entity.Property(x => x.DelayReason).HasMaxLength(500);
        entity.Property(x => x.Summary).HasColumnType("jsonb").IsRequired();
        entity.Property(x => x.CompletedAtUtc).HasColumnType("timestamp with time zone");
        foreach (var property in entity.Metadata.GetProperties().Where(x => !x.IsPrimaryKey()))
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.HasIndex(x => new { x.ActorId, x.CommandId }).IsUnique();
        entity.HasIndex(x => x.UserId).IsUnique();
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public static class AccountErasureAuditActions
{
    public const string Erased = "Conta.Excluida";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EraseAccountInput(Guid? CommandId, string? RequestedOn, string? EmailConfirmation,
    bool? PaidCycleRefundHandled, string? DelayReason);

public sealed record AccountErasureCountDto(string Category, long Count);

public sealed record AccountErasureBlockerDto(string Code, string Message);

public sealed record AccountErasurePreviewDto(Guid UserId, string UserName, string? Email, string EvaluatedAtUtc,
    bool Erased, string? ActivePaidCycleEndsAtUtc, IReadOnlyList<AccountErasureCountDto> Deleted,
    IReadOnlyList<AccountErasureCountDto> Kept, IReadOnlyList<AccountErasureBlockerDto> Blockers);

public sealed record AccountErasureResultDto(Guid UserId, Guid CommandId, string RequestedOn, string CompletedAtUtc,
    string RequesterEmail, string? DelayReason, IReadOnlyList<AccountErasureCountDto> Deleted,
    IReadOnlyList<AccountErasureCountDto> Kept);

public sealed record AccountErasureCommandDto(Guid CommandId, string State, AccountErasureResultDto? Result);
