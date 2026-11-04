using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace Agendamentos.Api.Contexts;

public enum ContextBookingStatus { Agendado, Concluido, Cancelado, NaoCompareceu }

public sealed class ContextBookingSettings
{
    public Guid UserId { get; set; }
    public Usuario User { get; set; } = null!;
    public int CancellationNoticeHours { get; set; } = 12;
    public DateTime? WorkingHoursSavedAtUtc { get; set; }
}

public sealed class ContextBookingSettingsConfiguration : IEntityTypeConfiguration<ContextBookingSettings>
{
    public void Configure(EntityTypeBuilder<ContextBookingSettings> entity)
    {
        entity.ToTable("ConfiguracoesAgendaParticular", table =>
            table.HasCheckConstraint("CK_ConfigAgendaParticular_Prazo", "\"CancellationNoticeHours\" BETWEEN 0 AND 168"));
        entity.HasKey(x => x.UserId);
        entity.Property(x => x.CancellationNoticeHours).HasDefaultValue(12);
        entity.Property(x => x.WorkingHoursSavedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

// A tabela é compartilhada pelos contextos para que as exclusões de profissional e espaço
// possam proteger toda a agenda v2 quando os vínculos empresariais forem ativados.
public sealed class ContextBooking
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PersonalOwnerId { get; set; }
    public Usuario? PersonalOwner { get; set; }
    public Guid? CompanyId { get; set; }
    public Empresa? Company { get; set; }
    public Guid ProfessionalId { get; set; }
    public Usuario Professional { get; set; } = null!;
    public Guid? SpaceId { get; set; }
    public EspacoEmpresa? Space { get; set; }
    public Guid CustomerId { get; set; }
    public ContextCustomer Customer { get; set; } = null!;
    public Guid IdentityCustomerId { get; set; }
    public ContextCustomer IdentityCustomer { get; set; } = null!;
    public Guid ServiceId { get; set; }
    public ContextService Service { get; set; } = null!;
    public required string ServiceName { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public NpgsqlRange<DateTime> TimeRange { get; private set; }
    public ContextBookingStatus Status { get; set; } = ContextBookingStatus.Agendado;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public bool? LateCancellation { get; set; }
    public bool AllowCustomerOverlap { get; set; }
    public Guid? SeriesId { get; set; }
    public int? SeriesIndex { get; set; }
    public string? CustomerLinkHash { get; set; }
    public bool CancelledByCustomer { get; set; }
    public string? CancellationNote { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? ArrivedAtUtc { get; set; }
    public string? Note { get; set; }
}

public sealed class ContextBookingConfiguration : IEntityTypeConfiguration<ContextBooking>
{
    public void Configure(EntityTypeBuilder<ContextBooking> entity)
    {
        entity.ToTable("AgendamentosContextuais", table =>
        {
            table.HasCheckConstraint("CK_AgendamentoContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_AgendamentoContextual_Espaco", "(\"CompanyId\" IS NULL AND \"SpaceId\" IS NULL AND \"PersonalOwnerId\" = \"ProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"SpaceId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_AgendamentoContextual_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");
            table.HasCheckConstraint("CK_AgendamentoContextual_Duracao", "\"DurationMinutes\" BETWEEN 1 AND 1439");
            table.HasCheckConstraint("CK_AgendamentoContextual_Preco", "\"Price\" >= 0");
            table.HasCheckConstraint("CK_AgendamentoContextual_Status", "\"Status\" IN ('Agendado', 'Concluido', 'Cancelado', 'NaoCompareceu')");
            table.HasCheckConstraint("CK_AgendamentoContextual_Serie", "(\"SeriesId\" IS NULL AND \"SeriesIndex\" IS NULL) OR (\"SeriesId\" IS NOT NULL AND \"SeriesIndex\" IS NOT NULL AND \"SeriesIndex\" > 0)");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ServiceName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Price).HasPrecision(12, 2);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.AllowCustomerOverlap).HasDefaultValue(false);
        entity.Property(x => x.CustomerLinkHash).HasMaxLength(64).IsConcurrencyToken();
        entity.Property(x => x.IdentityCustomerId).IsRequired();
        entity.Property(x => x.CancelledByCustomer).HasDefaultValue(false);
        entity.Property(x => x.CancellationNote).HasMaxLength(500);
        entity.Property(x => x.Note).HasMaxLength(500);
        entity.Property(x => x.ConfirmedAtUtc).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        entity.Property(x => x.ArrivedAtUtc).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        // Impede uma transição validada no horário antigo de sobrescrever uma remarcação.
        entity.Property(x => x.StartsAtUtc).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        entity.Property(x => x.EndsAtUtc).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        entity.Property(x => x.TimeRange).HasColumnType("tstzrange")
            .HasComputedColumnSql("tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", stored: true);
        entity.HasIndex(x => new { x.PersonalOwnerId, x.Date, x.Status });
        entity.HasIndex(x => new { x.CompanyId, x.Date });
        entity.HasIndex(x => new { x.CompanyId, x.CustomerId, x.Date });
        entity.HasIndex(x => x.IdentityCustomerId);
        entity.HasIndex(x => new { x.SeriesId, x.SeriesIndex }).IsUnique().HasFilter("\"SeriesId\" IS NOT NULL");
        entity.HasIndex(x => x.CustomerLinkHash).IsUnique().HasFilter("\"CustomerLinkHash\" IS NOT NULL");
        entity.HasOne(x => x.PersonalOwner).WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Professional).WithMany().HasForeignKey(x => x.ProfessionalId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Space).WithMany().HasForeignKey(x => x.SpaceId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.IdentityCustomer).WithMany().HasForeignKey(x => x.IdentityCustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
