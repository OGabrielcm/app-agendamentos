using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLocalCommunicationOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificationJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: true),
                    SeriesId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RecipientEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "character varying(12000)", maxLength: 12000, nullable: false),
                    DueAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    BookingStartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    ManualRetryCount = table.Column<int>(type: "integer", nullable: false),
                    FailureCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationJobs", x => x.Id);
                    table.CheckConstraint("CK_NotificationJob_Attempts", "\"AttemptCount\" >= 0 AND \"ManualRetryCount\" >= 0");
                    table.CheckConstraint("CK_NotificationJob_BookingTime", "(\"BookingId\" IS NOT NULL AND \"BookingStartsAtUtc\" IS NOT NULL) OR (\"SeriesId\" IS NOT NULL AND \"BookingStartsAtUtc\" IS NULL)");
                    table.CheckConstraint("CK_NotificationJob_Kind", "\"Kind\" IN ('Confirmation','SeriesConfirmation','Reminder24Hours','Reminder1Hour','Rescheduled','Cancelled')");
                    table.CheckConstraint("CK_NotificationJob_Owner", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_NotificationJob_Source", "num_nonnulls(\"BookingId\", \"SeriesId\") = 1");
                    table.CheckConstraint("CK_NotificationJob_Status", "\"Status\" IN ('Queued','Captured','Failed','Cancelled')");
                    table.ForeignKey(
                        name: "FK_NotificationJobs_AgendamentosContextuais_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AgendamentosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotificationJobs_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotificationJobs_ClientesContextuais_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotificationJobs_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LocalInboxEntries",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalInboxEntries", x => x.JobId);
                    table.ForeignKey(
                        name: "FK_LocalInboxEntries_NotificationJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "NotificationJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_BookingId_Status",
                table: "NotificationJobs",
                columns: new[] { "BookingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_CompanyId_CreatedAtUtc",
                table: "NotificationJobs",
                columns: new[] { "CompanyId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_CustomerId_Status",
                table: "NotificationJobs",
                columns: new[] { "CustomerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_PersonalOwnerId_CreatedAtUtc",
                table: "NotificationJobs",
                columns: new[] { "PersonalOwnerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_SeriesId_Status",
                table: "NotificationJobs",
                columns: new[] { "SeriesId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_Status_NextAttemptAtUtc",
                table: "NotificationJobs",
                columns: new[] { "Status", "NextAttemptAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "A reversão apagaria a fila e a caixa de testes com histórico de comunicação. Corrija para frente ou restaure um backup validado.");
        }
    }
}
