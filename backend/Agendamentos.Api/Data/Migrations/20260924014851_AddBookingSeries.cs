using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingSeries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SeriesId",
                table: "AgendamentosContextuais",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SeriesIndex",
                table: "AgendamentosContextuais",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_SeriesId_SeriesIndex",
                table: "AgendamentosContextuais",
                columns: new[] { "SeriesId", "SeriesIndex" },
                unique: true,
                filter: "\"SeriesId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AgendamentoContextual_Serie",
                table: "AgendamentosContextuais",
                sql: "(\"SeriesId\" IS NULL AND \"SeriesIndex\" IS NULL) OR (\"SeriesId\" IS NOT NULL AND \"SeriesIndex\" IS NOT NULL AND \"SeriesIndex\" > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AgendamentosContextuais_SeriesId_SeriesIndex",
                table: "AgendamentosContextuais");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AgendamentoContextual_Serie",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "SeriesId",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "SeriesIndex",
                table: "AgendamentosContextuais");
        }
    }
}
