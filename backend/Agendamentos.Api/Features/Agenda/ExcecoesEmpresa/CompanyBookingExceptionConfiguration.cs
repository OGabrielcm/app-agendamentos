using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Contexts;

public sealed class CompanyBookingExceptionProposalConfiguration : IEntityTypeConfiguration<CompanyBookingExceptionProposal>
{
    public void Configure(EntityTypeBuilder<CompanyBookingExceptionProposal> entity)
    {
        entity.ToTable("PropostasExcecaoAgenda", table =>
        {
            table.HasCheckConstraint("CK_ExcecaoAgenda_Id", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid");
            table.HasCheckConstraint("CK_ExcecaoAgenda_Intervalo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\" AND \"CreatedAtUtc\" < \"StartsAtUtc\"");
            table.HasCheckConstraint("CK_ExcecaoAgenda_Servico", "\"DurationMinutes\" BETWEEN 1 AND 1439 AND \"Price\" >= 0 AND length(btrim(\"ServiceName\")) > 0");
            table.HasCheckConstraint("CK_ExcecaoAgenda_Digest", "\"PreviewDigest\" ~ '^[0-9A-F]{64}$' AND \"FactsDigest\" ~ '^[0-9A-F]{64}$'");
            table.HasCheckConstraint("CK_ExcecaoAgenda_Contrato", "\"ContractVersion\" = 'm2-write-v0.4' AND \"FinancialTermsState\" IN ('Known','Unknown') AND length(btrim(\"TimeZoneId\")) > 0");
            table.HasCheckConstraint("CK_ExcecaoAgenda_Aceites", "(\"ProfessionalAcceptedAtUtc\" IS NULL OR (\"ProfessionalAcceptedAtUtc\" >= \"CreatedAtUtc\" AND \"ProfessionalAcceptedAtUtc\" < \"StartsAtUtc\")) AND (\"OwnerAcceptedAtUtc\" IS NULL OR (\"OwnerAcceptedAtUtc\" >= \"CreatedAtUtc\" AND \"OwnerAcceptedAtUtc\" < \"StartsAtUtc\"))");
            table.HasCheckConstraint("CK_ExcecaoAgenda_Estado", """
                ("Status" = 'AwaitingBoth' AND "ProfessionalAcceptedAtUtc" IS NULL AND "OwnerAcceptedAtUtc" IS NULL
                  AND "TerminalAtUtc" IS NULL AND "TerminalCausalAtUtc" IS NULL AND "TerminalReason" IS NULL AND "BookingId" IS NULL)
                OR ("Status" = 'AwaitingProfessional' AND "ProfessionalAcceptedAtUtc" IS NULL AND "OwnerAcceptedAtUtc" IS NOT NULL
                  AND "TerminalAtUtc" IS NULL AND "TerminalCausalAtUtc" IS NULL AND "TerminalReason" IS NULL AND "BookingId" IS NULL)
                OR ("Status" = 'AwaitingOwner' AND "ProfessionalAcceptedAtUtc" IS NOT NULL AND "OwnerAcceptedAtUtc" IS NULL
                  AND "TerminalAtUtc" IS NULL AND "TerminalCausalAtUtc" IS NULL AND "TerminalReason" IS NULL AND "BookingId" IS NULL)
                OR ("Status" = 'Effective' AND "ProfessionalAcceptedAtUtc" IS NOT NULL AND "OwnerAcceptedAtUtc" IS NOT NULL
                  AND "BookingId" IS NOT NULL AND "TerminalAtUtc" IS NOT NULL AND "TerminalCausalAtUtc" IS NOT NULL
                  AND "TerminalReason" IS NULL AND "TerminalAtUtc" = "TerminalCausalAtUtc"
                  AND "TerminalAtUtc" = greatest("ProfessionalAcceptedAtUtc", "OwnerAcceptedAtUtc"))
                OR ("Status" IN ('Declined','Withdrawn','Expired','Invalidated') AND "BookingId" IS NULL
                  AND "TerminalAtUtc" IS NOT NULL AND "TerminalCausalAtUtc" IS NOT NULL
                  AND NOT ("ProfessionalAcceptedAtUtc" IS NOT NULL AND "OwnerAcceptedAtUtc" IS NOT NULL)
                  AND (("Status" = 'Invalidated' AND "TerminalReason" IS NOT NULL AND "TerminalReason" IN ('PROPRIETARIO_ALTERADO','IDENTIDADE_CLIENTE_ALTERADA','ACORDO_ALTERADO','PROFISSIONAL_INDISPONIVEL','SAIDA_APROVADA'))
                    OR ("Status" <> 'Invalidated' AND "TerminalReason" IS NULL)))
                """);
            table.HasCheckConstraint("CK_ExcecaoAgenda_Terminal", """
                "TerminalAtUtc" IS NULL OR ("TerminalAtUtc" >= "CreatedAtUtc" AND
                  (("Status" = 'Expired' AND "TerminalCausalAtUtc" = "StartsAtUtc" AND "TerminalAtUtc" >= "StartsAtUtc")
                   OR ("Status" <> 'Expired' AND "TerminalCausalAtUtc" = "TerminalAtUtc" AND "TerminalAtUtc" < "StartsAtUtc")))
                """);
        });
        entity.HasKey(x => x.Id);
        entity.Ignore(x => x.ExpiresAtUtc);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsConcurrencyToken();
        entity.Property(x => x.ServiceName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Price).HasPrecision(12, 2);
        entity.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        entity.Property(x => x.FinancialTermsState).HasMaxLength(16).IsRequired();
        entity.Property(x => x.ContractVersion).HasMaxLength(32).IsRequired();
        entity.Property(x => x.PreviewDigest).HasColumnType("character(64)").IsRequired();
        entity.Property(x => x.FactsDigest).HasColumnType("character(64)").IsRequired();
        entity.Property(x => x.TerminalReason).HasMaxLength(48);
        foreach (var name in new[] { nameof(CompanyBookingExceptionProposal.StartsAtUtc),
            nameof(CompanyBookingExceptionProposal.EndsAtUtc), nameof(CompanyBookingExceptionProposal.CreatedAtUtc),
            nameof(CompanyBookingExceptionProposal.ProfessionalAcceptedAtUtc), nameof(CompanyBookingExceptionProposal.OwnerAcceptedAtUtc),
            nameof(CompanyBookingExceptionProposal.TerminalAtUtc), nameof(CompanyBookingExceptionProposal.TerminalCausalAtUtc) })
            entity.Property(name).HasColumnType("timestamp with time zone");
        entity.HasIndex(x => new { x.CompanyId, x.Status, x.StartsAtUtc });
        entity.HasIndex(x => new { x.ProfessionalId, x.Status, x.StartsAtUtc });
        entity.HasIndex(x => x.StartsAtUtc).HasFilter("\"Status\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner')");
        entity.HasIndex(x => x.CustomerId);
        entity.HasIndex(x => x.IdentityCustomerId);
        entity.HasIndex(x => x.BookingId).IsUnique().HasFilter("\"BookingId\" IS NOT NULL");
        entity.HasOne<Empresa>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ProfessionalId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.OwnerIdAtCreation).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<VinculoEmpresa>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.CurrentInvitationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.RootInvitationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<EspacoEmpresa>().WithMany().HasForeignKey(x => x.SpaceId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ContextService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ContextCustomer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ContextCustomer>().WithMany().HasForeignKey(x => x.IdentityCustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ContextBooking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompanyBookingExceptionDecisionConfiguration : IEntityTypeConfiguration<CompanyBookingExceptionDecision>
{
    public void Configure(EntityTypeBuilder<CompanyBookingExceptionDecision> entity)
    {
        entity.ToTable("DecisoesExcecaoAgenda", table =>
        {
            table.HasCheckConstraint("CK_DecisaoExcecao_Digest", "\"FactsDigest\" ~ '^[0-9A-F]{64}$' AND (\"PayloadHash\" IS NULL OR \"PayloadHash\" ~ '^[0-9A-F]{64}$')");
            table.HasCheckConstraint("CK_DecisaoExcecao_Comando", """
                ("Kind" IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw') AND
                  "ActorId" IS NOT NULL AND "CommandId" IS NOT NULL AND "CommandId" <> '00000000-0000-0000-0000-000000000000'::uuid AND "PayloadHash" IS NOT NULL)
                OR ("Kind" = 'Expire' AND "ActorId" IS NULL AND "CommandId" IS NULL AND "PayloadHash" IS NULL
                  AND NOT "ActedAsProfessional" AND NOT "ActedAsOwner")
                OR ("Kind" IN ('Invalidate','Effectivate') AND "ActorId" IS NOT NULL AND "CommandId" IS NULL AND "PayloadHash" IS NULL)
                """);
            table.HasCheckConstraint("CK_DecisaoExcecao_Tempo", "\"CausalAtUtc\" <= \"RecordedAtUtc\" AND (\"Kind\" = 'Expire' OR \"CausalAtUtc\" = \"RecordedAtUtc\")");
            table.HasCheckConstraint("CK_DecisaoExcecao_Estados", "\"FromStatus\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner') AND \"ToStatus\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner','Effective','Declined','Withdrawn','Expired','Invalidated')");
            table.HasCheckConstraint("CK_DecisaoExcecao_Observacoes", """
                "Kind" NOT IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw','Effectivate')
                OR ("ObservedOwnerId" IS NOT NULL AND "ObservedMembershipId" IS NOT NULL
                  AND "ObservedCurrentInvitationId" IS NOT NULL AND "ObservedRootInvitationId" IS NOT NULL)
                """);
            table.HasCheckConstraint("CK_DecisaoExcecao_Parte", "\"Kind\" NOT IN ('Decline','Withdraw','Invalidate') OR \"ActedAsProfessional\" OR \"ActedAsOwner\"");
            table.HasCheckConstraint("CK_DecisaoExcecao_Identidade", "\"Kind\" = 'Create' OR \"ObservedIdentityReviewId\" IS NULL");
            table.HasCheckConstraint("CK_DecisaoExcecao_Lado", "(\"Kind\" <> 'AcceptProfessional' OR \"ActedAsProfessional\") AND (\"Kind\" <> 'AcceptCompany' OR (\"ActedAsOwner\" AND \"ObservedOwnerId\" IS NOT NULL AND \"ObservedOwnerId\" = \"ActorId\"))");
            table.HasCheckConstraint("CK_DecisaoExcecao_Motivo", "(\"Kind\" = 'Invalidate' AND \"ReasonCode\" IS NOT NULL AND \"ReasonCode\" IN ('PROPRIETARIO_ALTERADO','IDENTIDADE_CLIENTE_ALTERADA','ACORDO_ALTERADO','PROFISSIONAL_INDISPONIVEL','SAIDA_APROVADA')) OR (\"Kind\" <> 'Invalidate' AND \"ReasonCode\" IS NULL)");
            table.HasCheckConstraint("CK_DecisaoExcecao_Efetivacao", "(\"Kind\" = 'Effectivate' AND \"TriggeredByDecisionId\" IS NOT NULL) OR (\"Kind\" <> 'Effectivate' AND \"TriggeredByDecisionId\" IS NULL)");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24);
        entity.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(24);
        entity.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(24);
        entity.Property(x => x.FactsDigest).HasColumnType("character(64)").IsRequired();
        entity.Property(x => x.PayloadHash).HasColumnType("character(64)");
        entity.Property(x => x.ReasonCode).HasMaxLength(48);
        entity.Property(x => x.CausalAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.RecordedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasIndex(x => new { x.ActorId, x.CommandId }).IsUnique().HasFilter("\"CommandId\" IS NOT NULL");
        entity.HasIndex(x => new { x.ProposalId, x.Kind }).IsUnique()
            .HasFilter("\"Kind\" IN ('Create','AcceptProfessional','AcceptCompany','Effectivate')");
        entity.HasIndex(x => x.ProposalId).IsUnique().HasFilter("\"Kind\" IN ('Decline','Withdraw','Expire','Invalidate','Effectivate')");
        entity.HasOne<CompanyBookingExceptionProposal>().WithMany().HasForeignKey(x => x.ProposalId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ObservedOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<VinculoEmpresa>().WithMany().HasForeignKey(x => x.ObservedMembershipId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.ObservedCurrentInvitationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.ObservedRootInvitationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CustomerDuplicateReview>().WithMany().HasForeignKey(x => x.ObservedIdentityReviewId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CompanyBookingExceptionDecision>().WithMany().HasForeignKey(x => x.TriggeredByDecisionId).OnDelete(DeleteBehavior.Restrict);
    }
}
