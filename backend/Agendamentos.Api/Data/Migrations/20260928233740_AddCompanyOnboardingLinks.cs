using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyOnboardingLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanyInvitationId",
                table: "AccountLinks",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountLinks_CompanyInvitationId",
                table: "AccountLinks",
                column: "CompanyInvitationId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountLinks_ConvitesEmpresa_CompanyInvitationId",
                table: "AccountLinks",
                column: "CompanyInvitationId",
                principalTable: "ConvitesEmpresa",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "Remover o vínculo dos links empresariais permitiria que versões antigas ignorassem revogação e validade do convite. Corrija para frente ou restaure um backup validado.");
        }
    }
}
