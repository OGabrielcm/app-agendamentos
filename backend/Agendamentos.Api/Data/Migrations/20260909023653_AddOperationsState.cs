using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationsState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OperationStates",
                columns: table => new
                {
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Sucesso = table.Column<bool>(type: "boolean", nullable: false),
                    UltimaTentativa = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UltimoSucesso = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Detalhe = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: true),
                    Tabelas = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationStates", x => x.Tipo);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationStates");
        }
    }
}
