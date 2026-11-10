using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddAccountMessageQueue : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountMessageAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<int>(type: "integer", nullable: false),
                    AccountLinkId = table.Column<Guid>(type: "uuid", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ProviderMessageId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ReservedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountMessageAttempts", x => x.Id);
                    table.UniqueConstraint("AK_AccountMessageAttempts_Id_JobId", x => new { x.Id, x.JobId });
                    table.CheckConstraint("CK_AccountMessageAttempt_Generation", "\"Generation\" BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_AccountMessageAttempt_Outcome", "\"Outcome\" IN ('Reservada','Aceita','Capturada','Falhou','Ambigua','Substituida')");
                    table.ForeignKey(
                        name: "FK_AccountMessageAttempts_AccountLinks_AccountLinkId",
                        column: x => x.AccountLinkId,
                        principalTable: "AccountLinks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccountMessageCaptures",
                columns: table => new
                {
                    AttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountMessageCaptures", x => x.AttemptId);
                    table.ForeignKey(
                        name: "FK_AccountMessageCaptures_AccountMessageAttempts_AttemptId",
                        column: x => x.AttemptId,
                        principalTable: "AccountMessageAttempts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccountMessageJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CurrentAttemptId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountMessageJobs", x => x.Id);
                    table.CheckConstraint("CK_AccountMessageJob_Budget", "\"AttemptCount\" BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_AccountMessageJob_Kind", "\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','SenhaAlterada')");
                    table.CheckConstraint("CK_AccountMessageJob_Lease", "(\"Status\" = 'Sending' AND \"CurrentAttemptId\" IS NOT NULL AND \"LeaseUntilUtc\" IS NOT NULL) OR (\"Status\" <> 'Sending' AND \"CurrentAttemptId\" IS NULL AND \"LeaseUntilUtc\" IS NULL)");
                    table.CheckConstraint("CK_AccountMessageJob_Status", "\"Status\" IN ('Queued','Sending','Sent','Captured','Failed','Cancelled')");
                    table.ForeignKey(
                        name: "FK_AccountMessageJobs_AccountMessageAttempts_CurrentAttemptId_~",
                        columns: x => new { x.CurrentAttemptId, x.Id },
                        principalTable: "AccountMessageAttempts",
                        principalColumns: new[] { "Id", "JobId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountMessageJobs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageAttempts_AccountLinkId",
                table: "AccountMessageAttempts",
                column: "AccountLinkId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageAttempts_JobId_Generation",
                table: "AccountMessageAttempts",
                columns: new[] { "JobId", "Generation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageJobs_CurrentAttemptId_Id",
                table: "AccountMessageJobs",
                columns: new[] { "CurrentAttemptId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageJobs_Status_NextAttemptAtUtc",
                table: "AccountMessageJobs",
                columns: new[] { "Status", "NextAttemptAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageJobs_UserId_Kind",
                table: "AccountMessageJobs",
                columns: new[] { "UserId", "Kind" },
                unique: true,
                filter: "\"Status\" = 'Queued'");

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageJobs_UserId_Kind_CreatedAtUtc",
                table: "AccountMessageJobs",
                columns: new[] { "UserId", "Kind", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_AccountMessageAttempts_AccountMessageJobs_JobId",
                table: "AccountMessageAttempts",
                column: "JobId",
                principalTable: "AccountMessageJobs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão apagaria mensagens e tentativas de conta. Corrija para frente ou restaure um backup validado.");
        }
    }
}
