using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkingHoursTimeBlocksAndBookingStatusDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "WorkingHoursSavedAtUtc",
                table: "ConfiguracoesAgendaParticular",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArrivedAtUtc",
                table: "AgendamentosContextuais",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAtUtc",
                table: "AgendamentosContextuais",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "AgendamentosContextuais",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BloqueiosHorario",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TimeRange = table.Column<NpgsqlRange<DateTime>>(type: "tstzrange", nullable: false, computedColumnSql: "tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", stored: true),
                    Reason = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BloqueiosHorario", x => x.Id);
                    table.CheckConstraint("CK_BloqueioHorario_Motivo", "length(\"Reason\") BETWEEN 1 AND 60 AND \"Reason\" = btrim(\"Reason\")");
                    table.CheckConstraint("CK_BloqueioHorario_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");
                    table.ForeignKey(
                        name: "FK_BloqueiosHorario_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HorariosAtendimento",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HorariosAtendimento", x => new { x.UserId, x.DayOfWeek, x.Position });
                    table.CheckConstraint("CK_HorarioAtendimento_Dia", "\"DayOfWeek\" BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_HorarioAtendimento_Periodo", "\"StartTime\" < \"EndTime\"");
                    table.CheckConstraint("CK_HorarioAtendimento_Posicao", "\"Position\" BETWEEN 1 AND 2");
                    table.ForeignKey(
                        name: "FK_HorariosAtendimento_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BloqueiosHorario_OwnerId_Date",
                table: "BloqueiosHorario",
                columns: new[] { "OwnerId", "Date" });

            migrationBuilder.Sql("""
                ALTER TABLE "BloqueiosHorario"
                  ADD CONSTRAINT "excl_bloqueio_dono"
                  EXCLUDE USING gist ("OwnerId" WITH =, "TimeRange" WITH &&);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "BloqueiosHorario")
                        OR EXISTS (SELECT 1 FROM "HorariosAtendimento")
                        OR EXISTS (SELECT 1 FROM "ConfiguracoesAgendaParticular" WHERE "WorkingHoursSavedAtUtc" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "AgendamentosContextuais"
                            WHERE "Note" IS NOT NULL OR "ConfirmedAtUtc" IS NOT NULL OR "ArrivedAtUtc" IS NOT NULL) THEN
                        RAISE EXCEPTION 'A reversão apagaria expediente, bloqueios, observações, confirmações ou chegadas registrados. Use uma correção progressiva.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "BloqueiosHorario");

            migrationBuilder.DropTable(
                name: "HorariosAtendimento");

            migrationBuilder.DropColumn(
                name: "WorkingHoursSavedAtUtc",
                table: "ConfiguracoesAgendaParticular");

            migrationBuilder.DropColumn(
                name: "ArrivedAtUtc",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "ConfirmedAtUtc",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "AgendamentosContextuais");
        }
    }
}
