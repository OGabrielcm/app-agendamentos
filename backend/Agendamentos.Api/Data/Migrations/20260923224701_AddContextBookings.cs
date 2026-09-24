using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddContextBookings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AgendamentosContextuais",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TimeRange = table.Column<NpgsqlRange<DateTime>>(type: "tstzrange", nullable: false, computedColumnSql: "tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", stored: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LateCancellation = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgendamentosContextuais", x => x.Id);
                    table.CheckConstraint("CK_AgendamentoContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_AgendamentoContextual_Duracao", "\"DurationMinutes\" BETWEEN 1 AND 1439");
                    table.CheckConstraint("CK_AgendamentoContextual_Espaco", "(\"CompanyId\" IS NULL AND \"SpaceId\" IS NULL AND \"PersonalOwnerId\" = \"ProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"SpaceId\" IS NOT NULL)");
                    table.CheckConstraint("CK_AgendamentoContextual_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");
                    table.CheckConstraint("CK_AgendamentoContextual_Preco", "\"Price\" >= 0");
                    table.CheckConstraint("CK_AgendamentoContextual_Status", "\"Status\" IN ('Agendado', 'Concluido', 'Cancelado', 'NaoCompareceu')");
                    table.ForeignKey(
                        name: "FK_AgendamentosContextuais_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AgendamentosContextuais_AspNetUsers_ProfessionalId",
                        column: x => x.ProfessionalId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AgendamentosContextuais_ClientesContextuais_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AgendamentosContextuais_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AgendamentosContextuais_EspacosEmpresa_SpaceId",
                        column: x => x.SpaceId,
                        principalTable: "EspacosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AgendamentosContextuais_ServicosContextuais_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "ServicosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConfiguracoesAgendaParticular",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CancellationNoticeHours = table.Column<int>(type: "integer", nullable: false, defaultValue: 12)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfiguracoesAgendaParticular", x => x.UserId);
                    table.CheckConstraint("CK_ConfigAgendaParticular_Prazo", "\"CancellationNoticeHours\" BETWEEN 0 AND 168");
                    table.ForeignKey(
                        name: "FK_ConfiguracoesAgendaParticular_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_CompanyId_Date",
                table: "AgendamentosContextuais",
                columns: new[] { "CompanyId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_CustomerId",
                table: "AgendamentosContextuais",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_PersonalOwnerId_Date_Status",
                table: "AgendamentosContextuais",
                columns: new[] { "PersonalOwnerId", "Date", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_ProfessionalId",
                table: "AgendamentosContextuais",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_ServiceId",
                table: "AgendamentosContextuais",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_SpaceId",
                table: "AgendamentosContextuais",
                column: "SpaceId");

            migrationBuilder.Sql("""
                ALTER TABLE "AgendamentosContextuais"
                  ADD CONSTRAINT "excl_v2_profissional"
                  EXCLUDE USING gist ("ProfessionalId" WITH =, "TimeRange" WITH &&)
                  WHERE ("Status" <> 'Cancelado');
                ALTER TABLE "AgendamentosContextuais"
                  ADD CONSTRAINT "excl_v2_espaco"
                  EXCLUDE USING gist ("SpaceId" WITH =, "TimeRange" WITH &&)
                  WHERE ("SpaceId" IS NOT NULL AND "Status" <> 'Cancelado');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgendamentosContextuais");

            migrationBuilder.DropTable(
                name: "ConfiguracoesAgendaParticular");
        }
    }
}
