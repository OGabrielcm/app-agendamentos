using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingTransferOrigins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OriginalProfessionalId",
                table: "PropostasMudancaAtendimento",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalSpaceId",
                table: "PropostasMudancaAtendimento",
                type: "uuid",
                nullable: true);

            // Todas as propostas anteriores tinham destino igual à origem.
            migrationBuilder.Sql("""
                UPDATE "PropostasMudancaAtendimento"
                SET "OriginalProfessionalId" = "ProfessionalId",
                    "OriginalSpaceId" = "SpaceId"
                WHERE "OriginalProfessionalId" IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "OriginalProfessionalId",
                table: "PropostasMudancaAtendimento",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_OriginalProfessionalId",
                table: "PropostasMudancaAtendimento",
                column: "OriginalProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_OriginalSpaceId",
                table: "PropostasMudancaAtendimento",
                column: "OriginalSpaceId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropostaAtendimento_Origem",
                table: "PropostasMudancaAtendimento",
                sql: "(\"CompanyId\" IS NULL AND \"OriginalSpaceId\" IS NULL AND \"PersonalOwnerId\" = \"OriginalProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"OriginalSpaceId\" IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_PropostasMudancaAtendimento_AspNetUsers_OriginalProfessiona~",
                table: "PropostasMudancaAtendimento",
                column: "OriginalProfessionalId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PropostasMudancaAtendimento_EspacosEmpresa_OriginalSpaceId",
                table: "PropostasMudancaAtendimento",
                column: "OriginalSpaceId",
                principalTable: "EspacosEmpresa",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "A reversão apagaria a origem histórica das transferências. Corrija para frente ou restaure um backup validado.");
        }
    }
}
