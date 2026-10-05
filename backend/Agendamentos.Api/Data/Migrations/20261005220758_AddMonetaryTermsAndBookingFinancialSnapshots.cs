using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddMonetaryTermsAndBookingFinancialSnapshots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CommissionBasis",
                table: "FinancialTermsVersions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionPercent",
                table: "FinancialTermsVersions",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "FinancialTermsVersions",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RentCents",
                table: "FinancialTermsVersions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RentPeriod",
                table: "FinancialTermsVersions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SettlementPeriod",
                table: "FinancialTermsVersions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BookingFinancialSnapshots",
                columns: table => new
                {
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    State = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OriginalServiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PriceCents = table.Column<long>(type: "bigint", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    AgreementInvitationId = table.Column<Guid>(type: "uuid", nullable: true),
                    FinancialTermsVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    FinancialTermsVersionNumber = table.Column<int>(type: "integer", nullable: true),
                    FinancialTermsEffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    RequiresAbsenceApproval = table.Column<bool>(type: "boolean", nullable: true),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    RentCents = table.Column<long>(type: "bigint", nullable: true),
                    RentPeriod = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CommissionPercent = table.Column<decimal>(type: "numeric", nullable: true),
                    CommissionBasis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SettlementPeriod = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CapturedById = table.Column<Guid>(type: "uuid", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingFinancialSnapshots", x => x.BookingId);
                    table.CheckConstraint("CK_BookingFinancialSnapshot_Context", "(\"State\" = 'Personal' AND \"PersonalOwnerId\" IS NOT NULL AND \"CompanyId\" IS NULL AND \"OriginalProfessionalId\" = \"PersonalOwnerId\" AND \"MembershipId\" IS NULL AND \"AgreementInvitationId\" IS NULL AND \"FinancialTermsVersionId\" IS NULL) OR (\"State\" IN ('Known', 'Unknown') AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"MembershipId\" IS NOT NULL)");
                    table.CheckConstraint("CK_BookingFinancialSnapshot_Money", "(\"Currency\" IS NULL AND \"RentCents\" IS NULL AND \"RentPeriod\" IS NULL AND \"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL AND \"SettlementPeriod\" IS NULL) OR (\"Currency\" IS NOT NULL AND \"Currency\" = 'BRL' AND \"SettlementPeriod\" IS NOT NULL AND \"SettlementPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly') AND (\"RentCents\" IS NOT NULL OR \"CommissionPercent\" IS NOT NULL) AND ((\"RentCents\" IS NULL AND \"RentPeriod\" IS NULL) OR (\"RentCents\" IS NOT NULL AND \"RentPeriod\" IS NOT NULL AND \"RentCents\" BETWEEN 0 AND 999999999999 AND \"RentPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly'))) AND ((\"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL) OR (\"CommissionPercent\" IS NOT NULL AND \"CommissionBasis\" IS NOT NULL AND \"CommissionPercent\" BETWEEN 0 AND 100 AND \"CommissionPercent\" = round(\"CommissionPercent\", 4) AND \"CommissionBasis\" IN ('Concluded', 'Received'))))");
                    table.CheckConstraint("CK_BookingFinancialSnapshot_Price", "\"PriceCents\" BETWEEN 0 AND 999999999999");
                    table.CheckConstraint("CK_BookingFinancialSnapshot_State", "(\"State\" = 'Known' AND \"FinancialTermsVersionId\" IS NOT NULL AND \"Currency\" IS NOT NULL) OR (\"State\" IN ('Unknown', 'Personal') AND \"Currency\" IS NULL)");
                    table.CheckConstraint("CK_BookingFinancialSnapshot_Version", "(\"FinancialTermsVersionId\" IS NULL AND \"FinancialTermsVersionNumber\" IS NULL AND \"FinancialTermsEffectiveFrom\" IS NULL AND \"RequiresAbsenceApproval\" IS NULL) OR (\"FinancialTermsVersionId\" IS NOT NULL AND \"FinancialTermsVersionNumber\" IS NOT NULL AND \"FinancialTermsVersionNumber\" > 0 AND \"FinancialTermsEffectiveFrom\" IS NOT NULL AND \"FinancialTermsEffectiveFrom\" <= \"OriginalServiceDate\" AND \"RequiresAbsenceApproval\" IS NOT NULL AND \"AgreementInvitationId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_AgendamentosContextuais_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AgendamentosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_AspNetUsers_CapturedById",
                        column: x => x.CapturedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_AspNetUsers_OriginalProfessionalId",
                        column: x => x.OriginalProfessionalId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_ConvitesEmpresa_AgreementInvitati~",
                        column: x => x.AgreementInvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_FinancialTermsVersions_FinancialT~",
                        column: x => x.FinancialTermsVersionId,
                        principalTable: "FinancialTermsVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFinancialSnapshots_VinculosEmpresa_MembershipId",
                        column: x => x.MembershipId,
                        principalTable: "VinculosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_FinancialTermsVersion_Monetary",
                table: "FinancialTermsVersions",
                sql: "(\"Currency\" IS NULL AND \"RentCents\" IS NULL AND \"RentPeriod\" IS NULL AND \"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL AND \"SettlementPeriod\" IS NULL) OR (\"Currency\" IS NOT NULL AND \"Currency\" = 'BRL' AND \"SettlementPeriod\" IS NOT NULL AND \"SettlementPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly') AND (\"RentCents\" IS NOT NULL OR \"CommissionPercent\" IS NOT NULL) AND ((\"RentCents\" IS NULL AND \"RentPeriod\" IS NULL) OR (\"RentCents\" IS NOT NULL AND \"RentPeriod\" IS NOT NULL AND \"RentCents\" BETWEEN 0 AND 999999999999 AND \"RentPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly'))) AND ((\"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL) OR (\"CommissionPercent\" IS NOT NULL AND \"CommissionBasis\" IS NOT NULL AND \"CommissionPercent\" BETWEEN 0 AND 100 AND \"CommissionPercent\" = round(\"CommissionPercent\", 4) AND \"CommissionBasis\" IN ('Concluded', 'Received'))))");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_AgreementInvitationId",
                table: "BookingFinancialSnapshots",
                column: "AgreementInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_CapturedById",
                table: "BookingFinancialSnapshots",
                column: "CapturedById");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_CompanyId",
                table: "BookingFinancialSnapshots",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_FinancialTermsVersionId",
                table: "BookingFinancialSnapshots",
                column: "FinancialTermsVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_MembershipId",
                table: "BookingFinancialSnapshots",
                column: "MembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_OriginalProfessionalId",
                table: "BookingFinancialSnapshots",
                column: "OriginalProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFinancialSnapshots_PersonalOwnerId",
                table: "BookingFinancialSnapshots",
                column: "PersonalOwnerId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão excluiria termos monetários e capturas financeiras. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
