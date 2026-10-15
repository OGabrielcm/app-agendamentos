using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace Agendamentos.Api.Contexts;

public enum BookingProposalStatus { Pending, Accepted, Rejected, Expired, Invalidated }

// Uma proposta pendente também representa a reserva temporária da alternativa.
public sealed class BookingChangeProposal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public ContextBooking Booking { get; set; } = null!;
    public Guid? PersonalOwnerId { get; set; }
    public Usuario? PersonalOwner { get; set; }
    public Guid? CompanyId { get; set; }
    public Empresa? Company { get; set; }
    public Guid CustomerId { get; set; }
    public ContextCustomer Customer { get; set; } = null!;
    public Guid IdentityCustomerId { get; set; }
    public ContextCustomer IdentityCustomer { get; set; } = null!;
    public Guid ProfessionalId { get; set; }
    public Usuario Professional { get; set; } = null!;
    public Guid? SpaceId { get; set; }
    public EspacoEmpresa? Space { get; set; }
    public Guid OriginalProfessionalId { get; set; }
    public Usuario OriginalProfessional { get; set; } = null!;
    public Guid? OriginalSpaceId { get; set; }
    public EspacoEmpresa? OriginalSpace { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public NpgsqlRange<DateTime> TimeRange { get; private set; }
    public DateOnly OriginalDate { get; set; }
    public TimeOnly OriginalStartTime { get; set; }
    public TimeOnly OriginalEndTime { get; set; }
    public DateTime OriginalStartsAtUtc { get; set; }
    public DateTime OriginalEndsAtUtc { get; set; }
    public BookingProposalStatus Status { get; set; } = BookingProposalStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
}

public sealed class BookingChangeProposalConfiguration : IEntityTypeConfiguration<BookingChangeProposal>
{
    public void Configure(EntityTypeBuilder<BookingChangeProposal> entity)
    {
        entity.ToTable("PropostasMudancaAtendimento", table =>
        {
            table.HasCheckConstraint("CK_PropostaAtendimento_Dono",
                "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_PropostaAtendimento_Espaco",
                "(\"CompanyId\" IS NULL AND \"SpaceId\" IS NULL AND \"PersonalOwnerId\" = \"ProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"SpaceId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_PropostaAtendimento_Origem",
                "(\"CompanyId\" IS NULL AND \"OriginalSpaceId\" IS NULL AND \"PersonalOwnerId\" = \"OriginalProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"OriginalSpaceId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_PropostaAtendimento_Periodo",
                "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");
            table.HasCheckConstraint("CK_PropostaAtendimento_Validade",
                "\"CreatedAtUtc\" < \"ExpiresAtUtc\" AND \"ExpiresAtUtc\" <= \"StartsAtUtc\" AND \"ExpiresAtUtc\" <= \"OriginalStartsAtUtc\"");
            table.HasCheckConstraint("CK_PropostaAtendimento_Status",
                "\"Status\" IN ('Pending','Accepted','Rejected','Expired','Invalidated')");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.StartsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.EndsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.OriginalStartsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.OriginalEndsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.ExpiresAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.DecidedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.IdentityCustomerId).IsRequired();
        entity.Property(x => x.TimeRange).HasColumnType("tstzrange")
            .HasComputedColumnSql("tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", stored: true);
        entity.HasIndex(x => x.BookingId).IsUnique().HasFilter("\"Status\" = 'Pending'");
        entity.HasIndex(x => x.IdentityCustomerId);
        entity.HasIndex(x => new { x.Status, x.ExpiresAtUtc });
        entity.HasIndex(x => new { x.PersonalOwnerId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.CompanyId, x.CreatedAtUtc });
        entity.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.IdentityCustomer).WithMany().HasForeignKey(x => x.IdentityCustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.PersonalOwner).WithMany().HasForeignKey(x => x.PersonalOwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Professional).WithMany().HasForeignKey(x => x.ProfessionalId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Space).WithMany().HasForeignKey(x => x.SpaceId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.OriginalProfessional).WithMany().HasForeignKey(x => x.OriginalProfessionalId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.OriginalSpace).WithMany().HasForeignKey(x => x.OriginalSpaceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
