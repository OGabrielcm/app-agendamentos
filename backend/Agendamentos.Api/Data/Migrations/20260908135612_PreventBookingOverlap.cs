using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreventBookingOverlap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<NpgsqlRange<DateTime>>(
                name: "FaixaHorario",
                table: "Agendamentos",
                type: "tsrange",
                nullable: false,
                computedColumnSql: "tsrange((\"Data\" + \"HoraInicio\")::timestamp, (\"Data\" + \"HoraFim\")::timestamp, '[)')",
                stored: true);
            migrationBuilder.Sql("""
                ALTER TABLE "Agendamentos"
                  ADD CONSTRAINT "excl_overlap_por_prestador"
                  EXCLUDE USING gist ("PrestadorId" WITH =, "FaixaHorario" WITH &&)
                  WHERE ("PrestadorId" IS NOT NULL AND "Status" <> 'Cancelado');
                ALTER TABLE "Agendamentos"
                  ADD CONSTRAINT "excl_overlap_global"
                  EXCLUDE USING gist ("FaixaHorario" WITH &&)
                  WHERE ("PrestadorId" IS NULL AND "Status" <> 'Cancelado');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Agendamentos" DROP CONSTRAINT "excl_overlap_global";
                ALTER TABLE "Agendamentos" DROP CONSTRAINT "excl_overlap_por_prestador";
                """);
            migrationBuilder.DropColumn(
                name: "FaixaHorario",
                table: "Agendamentos");
        }
    }
}
