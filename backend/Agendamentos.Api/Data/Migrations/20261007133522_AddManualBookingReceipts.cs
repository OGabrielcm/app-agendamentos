using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddManualBookingReceipts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ManualBookingReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceiverKind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ReceiverUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceiverName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    FinancialOwnerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PriceCents = table.Column<long>(type: "bigint", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    SnapshotState = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FinancialTermsVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualBookingReceipts", x => x.Id);
                    table.CheckConstraint("CK_ManualReceipt_Context", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_ManualReceipt_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("CK_ManualReceipt_KnownVersion", "\"SnapshotState\" <> 'Known' OR \"FinancialTermsVersionId\" IS NOT NULL");
                    table.CheckConstraint("CK_ManualReceipt_Mode", "(\"ReceiverKind\" = 'Personal' AND \"CompanyId\" IS NULL AND \"PersonalOwnerId\" = \"ActorId\" AND \"OriginalProfessionalId\" = \"ActorId\" AND \"FinancialOwnerUserId\" = \"ActorId\" AND \"FinancialOwnerUserId\" IS NOT NULL AND \"SnapshotState\" = 'Personal' AND \"FinancialTermsVersionId\" IS NULL) OR (\"ReceiverKind\" = 'ProfessionalDirect' AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"OriginalProfessionalId\" = \"ActorId\" AND \"FinancialOwnerUserId\" = \"ActorId\" AND \"FinancialOwnerUserId\" IS NOT NULL AND \"SnapshotState\" IN ('Known', 'Unknown')) OR (\"ReceiverKind\" = 'CompanyCash' AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"FinancialOwnerUserId\" IS NULL AND \"SnapshotState\" IN ('Known', 'Unknown'))");
                    table.CheckConstraint("CK_ManualReceipt_Names", "length(btrim(\"CustomerName\")) > 0 AND length(btrim(\"ServiceName\")) > 0 AND length(btrim(\"ReceiverName\")) > 0");
                    table.CheckConstraint("CK_ManualReceipt_Price", "\"PriceCents\" BETWEEN 1 AND 999999999999 AND \"Currency\" = 'BRL'");
                    table.CheckConstraint("CK_ManualReceipt_Receiver", "\"ReceiverUserId\" = \"ActorId\"");
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_AgendamentosContextuais_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AgendamentosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_AspNetUsers_FinancialOwnerUserId",
                        column: x => x.FinancialOwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_AspNetUsers_OriginalProfessionalId",
                        column: x => x.OriginalProfessionalId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_AspNetUsers_ReceiverUserId",
                        column: x => x.ReceiverUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_BookingFinancialSnapshots_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BookingFinancialSnapshots",
                        principalColumn: "BookingId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_ClientesContextuais_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_FinancialTermsVersions_FinancialTerms~",
                        column: x => x.FinancialTermsVersionId,
                        principalTable: "FinancialTermsVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualBookingReceipts_ServicosContextuais_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "ServicosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_ActorId_CommandId",
                table: "ManualBookingReceipts",
                columns: new[] { "ActorId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_BookingId",
                table: "ManualBookingReceipts",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_CompanyId_ConfirmedAtUtc",
                table: "ManualBookingReceipts",
                columns: new[] { "CompanyId", "ConfirmedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_CustomerId",
                table: "ManualBookingReceipts",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_FinancialOwnerUserId_ConfirmedAtUtc",
                table: "ManualBookingReceipts",
                columns: new[] { "FinancialOwnerUserId", "ConfirmedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_FinancialTermsVersionId",
                table: "ManualBookingReceipts",
                column: "FinancialTermsVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_OriginalProfessionalId",
                table: "ManualBookingReceipts",
                column: "OriginalProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_PersonalOwnerId",
                table: "ManualBookingReceipts",
                column: "PersonalOwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_ReceiverUserId",
                table: "ManualBookingReceipts",
                column: "ReceiverUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualBookingReceipts_ServiceId",
                table: "ManualBookingReceipts",
                column: "ServiceId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão excluiria recebimentos manuais e seu histórico financeiro. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
