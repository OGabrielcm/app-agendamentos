using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RetireLegacyPrototype : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Prestadores_PrestadorId",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Agendamentos");

            migrationBuilder.DropTable(
                name: "ServicoDisponibilidades");

            migrationBuilder.DropTable(
                name: "Clientes");

            migrationBuilder.DropTable(
                name: "Prestadores");

            migrationBuilder.DropTable(
                name: "Servicos");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_PrestadorId",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Usuario_PapelVinculo",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "Papel",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "PrestadorId",
                table: "AspNetUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Recriar tabelas vazias não recupera os dados descartados pelo corte.
            throw new NotSupportedException("RetireLegacyPrototype não permite reversão. Restaure um backup validado em ambiente separado ou corrija para frente.");
        }
    }
}
