using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public static class CompanyPaidCycleAuditActions
{
    public const string Registered = "AssinaturaEmpresa.CicloPagoRegistrado";
    public const string Annulled = "AssinaturaEmpresa.CicloPagoAnulado";
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { Registered, Annulled });
}

public sealed class CompanyPaidCycleCommand
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorId { get; set; }
    public Guid CommandId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid CycleId { get; set; }
    public required string PayloadHash { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}

public sealed class CompanyPaidCycleAnnulment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CycleId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ActorId { get; set; }
    public Guid CommandId { get; set; }
    public required string Reason { get; set; }
    public required string PayloadHash { get; set; }
    public DateTime AnnulledAtUtc { get; set; }
}

public sealed class CompanyPaidCycleCommandConfiguration : IEntityTypeConfiguration<CompanyPaidCycleCommand>
{
    public void Configure(EntityTypeBuilder<CompanyPaidCycleCommand> entity)
    {
        entity.ToTable("CompanyPaidCycleCommands", table =>
        {
            table.HasCheckConstraint("CK_PaidCycleCommand_Identity",
                "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000' AND \"CompanyId\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_PaidCycleCommand_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
        entity.Property(x => x.RecordedAtUtc).HasColumnType("timestamp with time zone");
        foreach (var property in entity.Metadata.GetProperties().Where(x => !x.IsPrimaryKey()))
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.HasIndex(x => new { x.ActorId, x.CommandId }).IsUnique();
        entity.HasIndex(x => x.CycleId).IsUnique();
        entity.HasIndex(x => x.CompanyId);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Empresa>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SubscriptionPaidCycle>().WithMany().HasForeignKey(x => x.CycleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompanyPaidCycleAnnulmentConfiguration : IEntityTypeConfiguration<CompanyPaidCycleAnnulment>
{
    public void Configure(EntityTypeBuilder<CompanyPaidCycleAnnulment> entity)
    {
        entity.ToTable("CompanyPaidCycleAnnulments", table =>
        {
            table.HasCheckConstraint("CK_PaidCycleAnnulment_Identity",
                "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000' AND \"CompanyId\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_PaidCycleAnnulment_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint("CK_PaidCycleAnnulment_Reason",
                "\"Reason\" = btrim(\"Reason\") AND length(\"Reason\") BETWEEN 10 AND 500 AND \"Reason\" !~ '[[:cntrl:]]'");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        entity.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
        entity.Property(x => x.AnnulledAtUtc).HasColumnType("timestamp with time zone");
        foreach (var property in entity.Metadata.GetProperties().Where(x => !x.IsPrimaryKey()))
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        entity.HasIndex(x => x.CycleId).IsUnique();
        entity.HasIndex(x => new { x.ActorId, x.CommandId }).IsUnique();
        entity.HasIndex(x => x.CompanyId);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Empresa>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SubscriptionPaidCycle>().WithMany().HasForeignKey(x => x.CycleId).OnDelete(DeleteBehavior.Restrict);
    }
}
