using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyAgreementChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReplacesInvitationId",
                table: "ConvitesEmpresa",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesEmpresa_ReplacesInvitationId",
                table: "ConvitesEmpresa",
                column: "ReplacesInvitationId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConvitesEmpresa_ConvitesEmpresa_ReplacesInvitationId",
                table: "ConvitesEmpresa",
                column: "ReplacesInvitationId",
                principalTable: "ConvitesEmpresa",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "A reversão apagaria o histórico das alterações de acordo. Corrija para frente ou restaure um backup validado.");
        }
    }
}
