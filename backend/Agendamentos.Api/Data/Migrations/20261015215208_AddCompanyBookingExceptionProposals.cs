using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddCompanyBookingExceptionProposals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PropostasExcecaoAgenda",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrentInvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RootInvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerIdAtCreation = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdentityCustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinancialTermsState = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ConfirmSimultaneous = table.Column<bool>(type: "boolean", nullable: false),
                    PreviewDigest = table.Column<string>(type: "character(64)", nullable: false),
                    FactsDigest = table.Column<string>(type: "character(64)", nullable: false),
                    ContractVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ProfessionalAcceptedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OwnerAcceptedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TerminalAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TerminalCausalAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TerminalReason = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropostasExcecaoAgenda", x => x.Id);
                    table.CheckConstraint("CK_ExcecaoAgenda_Aceites", "(\"ProfessionalAcceptedAtUtc\" IS NULL OR (\"ProfessionalAcceptedAtUtc\" >= \"CreatedAtUtc\" AND \"ProfessionalAcceptedAtUtc\" < \"StartsAtUtc\")) AND (\"OwnerAcceptedAtUtc\" IS NULL OR (\"OwnerAcceptedAtUtc\" >= \"CreatedAtUtc\" AND \"OwnerAcceptedAtUtc\" < \"StartsAtUtc\"))");
                    table.CheckConstraint("CK_ExcecaoAgenda_Contrato", "\"ContractVersion\" = 'm2-write-v0.4' AND \"FinancialTermsState\" IN ('Known','Unknown') AND length(btrim(\"TimeZoneId\")) > 0");
                    table.CheckConstraint("CK_ExcecaoAgenda_Digest", "\"PreviewDigest\" ~ '^[0-9A-F]{64}$' AND \"FactsDigest\" ~ '^[0-9A-F]{64}$'");
                    table.CheckConstraint("CK_ExcecaoAgenda_Estado", "(\"Status\" = 'AwaitingBoth' AND \"ProfessionalAcceptedAtUtc\" IS NULL AND \"OwnerAcceptedAtUtc\" IS NULL\n  AND \"TerminalAtUtc\" IS NULL AND \"TerminalCausalAtUtc\" IS NULL AND \"TerminalReason\" IS NULL AND \"BookingId\" IS NULL)\nOR (\"Status\" = 'AwaitingProfessional' AND \"ProfessionalAcceptedAtUtc\" IS NULL AND \"OwnerAcceptedAtUtc\" IS NOT NULL\n  AND \"TerminalAtUtc\" IS NULL AND \"TerminalCausalAtUtc\" IS NULL AND \"TerminalReason\" IS NULL AND \"BookingId\" IS NULL)\nOR (\"Status\" = 'AwaitingOwner' AND \"ProfessionalAcceptedAtUtc\" IS NOT NULL AND \"OwnerAcceptedAtUtc\" IS NULL\n  AND \"TerminalAtUtc\" IS NULL AND \"TerminalCausalAtUtc\" IS NULL AND \"TerminalReason\" IS NULL AND \"BookingId\" IS NULL)\nOR (\"Status\" = 'Effective' AND \"ProfessionalAcceptedAtUtc\" IS NOT NULL AND \"OwnerAcceptedAtUtc\" IS NOT NULL\n  AND \"BookingId\" IS NOT NULL AND \"TerminalAtUtc\" IS NOT NULL AND \"TerminalCausalAtUtc\" IS NOT NULL\n  AND \"TerminalReason\" IS NULL AND \"TerminalAtUtc\" = \"TerminalCausalAtUtc\"\n  AND \"TerminalAtUtc\" = greatest(\"ProfessionalAcceptedAtUtc\", \"OwnerAcceptedAtUtc\"))\nOR (\"Status\" IN ('Declined','Withdrawn','Expired','Invalidated') AND \"BookingId\" IS NULL\n  AND \"TerminalAtUtc\" IS NOT NULL AND \"TerminalCausalAtUtc\" IS NOT NULL\n  AND NOT (\"ProfessionalAcceptedAtUtc\" IS NOT NULL AND \"OwnerAcceptedAtUtc\" IS NOT NULL)\n  AND ((\"Status\" = 'Invalidated' AND \"TerminalReason\" IS NOT NULL AND \"TerminalReason\" IN ('PROPRIETARIO_ALTERADO','IDENTIDADE_CLIENTE_ALTERADA','ACORDO_ALTERADO','PROFISSIONAL_INDISPONIVEL','SAIDA_APROVADA'))\n    OR (\"Status\" <> 'Invalidated' AND \"TerminalReason\" IS NULL)))");
                    table.CheckConstraint("CK_ExcecaoAgenda_Id", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("CK_ExcecaoAgenda_Intervalo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\" AND \"CreatedAtUtc\" < \"StartsAtUtc\"");
                    table.CheckConstraint("CK_ExcecaoAgenda_Servico", "\"DurationMinutes\" BETWEEN 1 AND 1439 AND \"Price\" >= 0 AND length(btrim(\"ServiceName\")) > 0");
                    table.CheckConstraint("CK_ExcecaoAgenda_Terminal", "\"TerminalAtUtc\" IS NULL OR (\"TerminalAtUtc\" >= \"CreatedAtUtc\" AND\n  ((\"Status\" = 'Expired' AND \"TerminalCausalAtUtc\" = \"StartsAtUtc\" AND \"TerminalAtUtc\" >= \"StartsAtUtc\")\n   OR (\"Status\" <> 'Expired' AND \"TerminalCausalAtUtc\" = \"TerminalAtUtc\" AND \"TerminalAtUtc\" < \"StartsAtUtc\")))");
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_AgendamentosContextuais_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AgendamentosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_AspNetUsers_OwnerIdAtCreation",
                        column: x => x.OwnerIdAtCreation,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_AspNetUsers_ProfessionalId",
                        column: x => x.ProfessionalId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_ClientesContextuais_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_ClientesContextuais_IdentityCustomer~",
                        column: x => x.IdentityCustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_ConvitesEmpresa_CurrentInvitationId",
                        column: x => x.CurrentInvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_ConvitesEmpresa_RootInvitationId",
                        column: x => x.RootInvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_EspacosEmpresa_SpaceId",
                        column: x => x.SpaceId,
                        principalTable: "EspacosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_ServicosContextuais_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "ServicosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasExcecaoAgenda_VinculosEmpresa_MembershipId",
                        column: x => x.MembershipId,
                        principalTable: "VinculosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DecisoesExcecaoAgenda",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: true),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: true),
                    PayloadHash = table.Column<string>(type: "character(64)", nullable: true),
                    FactsDigest = table.Column<string>(type: "character(64)", nullable: false),
                    ActedAsProfessional = table.Column<bool>(type: "boolean", nullable: false),
                    ActedAsOwner = table.Column<bool>(type: "boolean", nullable: false),
                    ObservedOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ObservedMembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    ObservedCurrentInvitationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ObservedRootInvitationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ObservedIdentityReviewId = table.Column<Guid>(type: "uuid", nullable: true),
                    FromStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ToStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    CausalAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TriggeredByDecisionId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisoesExcecaoAgenda", x => x.Id);
                    table.CheckConstraint("CK_DecisaoExcecao_Comando", "(\"Kind\" IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw') AND\n  \"ActorId\" IS NOT NULL AND \"CommandId\" IS NOT NULL AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PayloadHash\" IS NOT NULL)\nOR (\"Kind\" = 'Expire' AND \"ActorId\" IS NULL AND \"CommandId\" IS NULL AND \"PayloadHash\" IS NULL\n  AND NOT \"ActedAsProfessional\" AND NOT \"ActedAsOwner\")\nOR (\"Kind\" IN ('Invalidate','Effectivate') AND \"ActorId\" IS NOT NULL AND \"CommandId\" IS NULL AND \"PayloadHash\" IS NULL)");
                    table.CheckConstraint("CK_DecisaoExcecao_Digest", "\"FactsDigest\" ~ '^[0-9A-F]{64}$' AND (\"PayloadHash\" IS NULL OR \"PayloadHash\" ~ '^[0-9A-F]{64}$')");
                    table.CheckConstraint("CK_DecisaoExcecao_Efetivacao", "(\"Kind\" = 'Effectivate' AND \"TriggeredByDecisionId\" IS NOT NULL) OR (\"Kind\" <> 'Effectivate' AND \"TriggeredByDecisionId\" IS NULL)");
                    table.CheckConstraint("CK_DecisaoExcecao_Estados", "\"FromStatus\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner') AND \"ToStatus\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner','Effective','Declined','Withdrawn','Expired','Invalidated')");
                    table.CheckConstraint("CK_DecisaoExcecao_Identidade", "\"Kind\" = 'Create' OR \"ObservedIdentityReviewId\" IS NULL");
                    table.CheckConstraint("CK_DecisaoExcecao_Lado", "(\"Kind\" <> 'AcceptProfessional' OR \"ActedAsProfessional\") AND (\"Kind\" <> 'AcceptCompany' OR (\"ActedAsOwner\" AND \"ObservedOwnerId\" IS NOT NULL AND \"ObservedOwnerId\" = \"ActorId\"))");
                    table.CheckConstraint("CK_DecisaoExcecao_Motivo", "(\"Kind\" = 'Invalidate' AND \"ReasonCode\" IS NOT NULL AND \"ReasonCode\" IN ('PROPRIETARIO_ALTERADO','IDENTIDADE_CLIENTE_ALTERADA','ACORDO_ALTERADO','PROFISSIONAL_INDISPONIVEL','SAIDA_APROVADA')) OR (\"Kind\" <> 'Invalidate' AND \"ReasonCode\" IS NULL)");
                    table.CheckConstraint("CK_DecisaoExcecao_Observacoes", "\"Kind\" NOT IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw','Effectivate')\nOR (\"ObservedOwnerId\" IS NOT NULL AND \"ObservedMembershipId\" IS NOT NULL\n  AND \"ObservedCurrentInvitationId\" IS NOT NULL AND \"ObservedRootInvitationId\" IS NOT NULL)");
                    table.CheckConstraint("CK_DecisaoExcecao_Parte", "\"Kind\" NOT IN ('Decline','Withdraw','Invalidate') OR \"ActedAsProfessional\" OR \"ActedAsOwner\"");
                    table.CheckConstraint("CK_DecisaoExcecao_Tempo", "\"CausalAtUtc\" <= \"RecordedAtUtc\" AND (\"Kind\" = 'Expire' OR \"CausalAtUtc\" = \"RecordedAtUtc\")");
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_AspNetUsers_ObservedOwnerId",
                        column: x => x.ObservedOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_ConvitesEmpresa_ObservedCurrentInvita~",
                        column: x => x.ObservedCurrentInvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_ConvitesEmpresa_ObservedRootInvitatio~",
                        column: x => x.ObservedRootInvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_DecisoesExcecaoAgenda_TriggeredByDeci~",
                        column: x => x.TriggeredByDecisionId,
                        principalTable: "DecisoesExcecaoAgenda",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_PropostasExcecaoAgenda_ProposalId",
                        column: x => x.ProposalId,
                        principalTable: "PropostasExcecaoAgenda",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_RevisoesClientesSemelhantes_ObservedI~",
                        column: x => x.ObservedIdentityReviewId,
                        principalTable: "RevisoesClientesSemelhantes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisoesExcecaoAgenda_VinculosEmpresa_ObservedMembershipId",
                        column: x => x.ObservedMembershipId,
                        principalTable: "VinculosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ActorId_CommandId",
                table: "DecisoesExcecaoAgenda",
                columns: new[] { "ActorId", "CommandId" },
                unique: true,
                filter: "\"CommandId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ObservedCurrentInvitationId",
                table: "DecisoesExcecaoAgenda",
                column: "ObservedCurrentInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ObservedIdentityReviewId",
                table: "DecisoesExcecaoAgenda",
                column: "ObservedIdentityReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ObservedMembershipId",
                table: "DecisoesExcecaoAgenda",
                column: "ObservedMembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ObservedOwnerId",
                table: "DecisoesExcecaoAgenda",
                column: "ObservedOwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ObservedRootInvitationId",
                table: "DecisoesExcecaoAgenda",
                column: "ObservedRootInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ProposalId",
                table: "DecisoesExcecaoAgenda",
                column: "ProposalId",
                unique: true,
                filter: "\"Kind\" IN ('Decline','Withdraw','Expire','Invalidate','Effectivate')");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_ProposalId_Kind",
                table: "DecisoesExcecaoAgenda",
                columns: new[] { "ProposalId", "Kind" },
                unique: true,
                filter: "\"Kind\" IN ('Create','AcceptProfessional','AcceptCompany','Effectivate')");

            migrationBuilder.CreateIndex(
                name: "IX_DecisoesExcecaoAgenda_TriggeredByDecisionId",
                table: "DecisoesExcecaoAgenda",
                column: "TriggeredByDecisionId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_BookingId",
                table: "PropostasExcecaoAgenda",
                column: "BookingId",
                unique: true,
                filter: "\"BookingId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_CompanyId_Status_StartsAtUtc",
                table: "PropostasExcecaoAgenda",
                columns: new[] { "CompanyId", "Status", "StartsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_CreatedById",
                table: "PropostasExcecaoAgenda",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_CurrentInvitationId",
                table: "PropostasExcecaoAgenda",
                column: "CurrentInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_CustomerId",
                table: "PropostasExcecaoAgenda",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_IdentityCustomerId",
                table: "PropostasExcecaoAgenda",
                column: "IdentityCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_MembershipId",
                table: "PropostasExcecaoAgenda",
                column: "MembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_OwnerIdAtCreation",
                table: "PropostasExcecaoAgenda",
                column: "OwnerIdAtCreation");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_ProfessionalId_Status_StartsAtUtc",
                table: "PropostasExcecaoAgenda",
                columns: new[] { "ProfessionalId", "Status", "StartsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_RootInvitationId",
                table: "PropostasExcecaoAgenda",
                column: "RootInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_ServiceId",
                table: "PropostasExcecaoAgenda",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_SpaceId",
                table: "PropostasExcecaoAgenda",
                column: "SpaceId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasExcecaoAgenda_StartsAtUtc",
                table: "PropostasExcecaoAgenda",
                column: "StartsAtUtc",
                filter: "\"Status\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner')");
            migrationBuilder.Sql(CompanyBookingExceptionSchema.Up);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(CompanyBookingExceptionSchema.Down);
            migrationBuilder.DropTable(
                name: "DecisoesExcecaoAgenda");

            migrationBuilder.DropTable(
                name: "PropostasExcecaoAgenda");
        }
    }
}
