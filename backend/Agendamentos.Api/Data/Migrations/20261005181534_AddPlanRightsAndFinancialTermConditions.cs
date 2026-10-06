using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddPlanRightsAndFinancialTermConditions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinancialTermsVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    AgreementInvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    RequiresAbsenceApproval = table.Column<bool>(type: "boolean", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ProposedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DecidedById = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialTermsVersions", x => x.Id);
                    table.CheckConstraint("CK_FinancialTermsVersion_Decision", "(\"Status\" = 'Pending' AND \"DecidedById\" IS NULL AND \"DecidedAtUtc\" IS NULL) OR (\"Status\" IN ('Accepted', 'Declined', 'Revoked') AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" IS NOT NULL)");
                    table.CheckConstraint("CK_FinancialTermsVersion_Number", "\"VersionNumber\" > 0");
                    table.ForeignKey(
                        name: "FK_FinancialTermsVersions_AspNetUsers_DecidedById",
                        column: x => x.DecidedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialTermsVersions_AspNetUsers_ProposedById",
                        column: x => x.ProposedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialTermsVersions_ConvitesEmpresa_AgreementInvitationId",
                        column: x => x.AgreementInvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialTermsVersions_VinculosEmpresa_MembershipId",
                        column: x => x.MembershipId,
                        principalTable: "VinculosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPaidCycles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    SpaceLimit = table.Column<int>(type: "integer", nullable: true),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Origin = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    EvidenceReference = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPaidCycles", x => x.Id);
                    table.CheckConstraint("CK_PaidCycle_Capacity", "(\"PersonalOwnerId\" IS NOT NULL AND \"SpaceLimit\" IS NULL) OR (\"CompanyId\" IS NOT NULL AND \"SpaceLimit\" IN (5,10,20) AND \"SpaceLimit\" IS NOT NULL)");
                    table.CheckConstraint("CK_PaidCycle_Context", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_PaidCycle_Evidence", "length(btrim(\"EvidenceReference\")) > 0");
                    table.CheckConstraint("CK_PaidCycle_Origin", "\"Origin\" IN ('ApprovedPayment','SyntheticTest')");
                    table.CheckConstraint("CK_PaidCycle_Period", "\"StartsAtUtc\" < \"EndsAtUtc\"");
                    table.ForeignKey(
                        name: "FK_SubscriptionPaidCycles_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPaidCycles_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialTermsNotices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialTermsNotices", x => x.Id);
                    table.CheckConstraint("CK_FinancialTermsNotice_Kind", "\"Kind\" IN ('Proposed', 'Accepted', 'Declined', 'Revoked')");
                    table.ForeignKey(
                        name: "FK_FinancialTermsNotices_AspNetUsers_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialTermsNotices_FinancialTermsVersions_VersionId",
                        column: x => x.VersionId,
                        principalTable: "FinancialTermsVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsNotices_RecipientId_CreatedAtUtc",
                table: "FinancialTermsNotices",
                columns: new[] { "RecipientId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsNotices_VersionId_RecipientId_Kind",
                table: "FinancialTermsNotices",
                columns: new[] { "VersionId", "RecipientId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsVersions_AgreementInvitationId",
                table: "FinancialTermsVersions",
                column: "AgreementInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsVersions_DecidedById",
                table: "FinancialTermsVersions",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsVersions_MembershipId_AgreementInvitationId",
                table: "FinancialTermsVersions",
                columns: new[] { "MembershipId", "AgreementInvitationId" },
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsVersions_MembershipId_AgreementInvitationId_E~",
                table: "FinancialTermsVersions",
                columns: new[] { "MembershipId", "AgreementInvitationId", "EffectiveFrom" },
                unique: true,
                filter: "\"Status\" = 'Accepted'");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsVersions_MembershipId_VersionNumber",
                table: "FinancialTermsVersions",
                columns: new[] { "MembershipId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTermsVersions_ProposedById",
                table: "FinancialTermsVersions",
                column: "ProposedById");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaidCycles_CompanyId_StartsAtUtc",
                table: "SubscriptionPaidCycles",
                columns: new[] { "CompanyId", "StartsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaidCycles_Origin_EvidenceReference",
                table: "SubscriptionPaidCycles",
                columns: new[] { "Origin", "EvidenceReference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaidCycles_PersonalOwnerId_StartsAtUtc",
                table: "SubscriptionPaidCycles",
                columns: new[] { "PersonalOwnerId", "StartsAtUtc" });
            migrationBuilder.Sql("""
                ALTER TABLE "SubscriptionPaidCycles"
                ADD CONSTRAINT "excl_paid_cycle_personal"
                EXCLUDE USING gist ("PersonalOwnerId" WITH =, tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&)
                WHERE ("PersonalOwnerId" IS NOT NULL);
                ALTER TABLE "SubscriptionPaidCycles"
                ADD CONSTRAINT "excl_paid_cycle_company"
                EXCLUDE USING gist ("CompanyId" WITH =, tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&)
                WHERE ("CompanyId" IS NOT NULL);
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão excluiria ciclos pagos e condições aceitas. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
