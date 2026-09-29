using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingProposalNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_NotificationJob_Kind",
                table: "NotificationJobs");

            migrationBuilder.AddColumn<Guid>(
                name: "ProposalId",
                table: "NotificationJobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationJobs_ProposalId",
                table: "NotificationJobs",
                column: "ProposalId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationJob_Kind",
                table: "NotificationJobs",
                sql: "\"Kind\" IN ('Confirmation','SeriesConfirmation','Reminder24Hours','Reminder1Hour','Rescheduled','ChangeProposed','Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationJob_Proposal",
                table: "NotificationJobs",
                sql: "(\"Kind\" = 'ChangeProposed' AND \"ProposalId\" IS NOT NULL) OR (\"Kind\" <> 'ChangeProposed' AND \"ProposalId\" IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_NotificationJobs_PropostasMudancaAtendimento_ProposalId",
                table: "NotificationJobs",
                column: "ProposalId",
                principalTable: "PropostasMudancaAtendimento",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "A reversão apagaria o vínculo histórico entre proposta e comunicação. Corrija para frente ou restaure um backup validado.");
        }
    }
}
