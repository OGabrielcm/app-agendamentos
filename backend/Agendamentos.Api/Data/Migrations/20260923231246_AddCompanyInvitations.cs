using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AcceptedInvitationId",
                table: "VinculosEmpresa",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConvitesEmpresa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    InviteeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ResolvedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConvitesEmpresa", x => x.Id);
                    table.CheckConstraint("CK_ConviteEmpresa_Validade", "\"CreatedAtUtc\" < \"ExpiresAtUtc\"");
                    table.ForeignKey(
                        name: "FK_ConvitesEmpresa_AspNetUsers_InviteeId",
                        column: x => x.InviteeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConvitesEmpresa_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PeriodosContratados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                    StartsAt = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndsAt = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodosContratados", x => x.Id);
                    table.CheckConstraint("CK_PeriodoContratado_Dia", "\"DayOfWeek\" BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_PeriodoContratado_Horas", "\"StartsAt\" < \"EndsAt\"");
                    table.ForeignKey(
                        name: "FK_PeriodosContratados_ConvitesEmpresa_InvitationId",
                        column: x => x.InvitationId,
                        principalTable: "ConvitesEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PeriodosContratados_EspacosEmpresa_SpaceId",
                        column: x => x.SpaceId,
                        principalTable: "EspacosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VinculosEmpresa_AcceptedInvitationId",
                table: "VinculosEmpresa",
                column: "AcceptedInvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesEmpresa_CompanyId_InviteeId_Status",
                table: "ConvitesEmpresa",
                columns: new[] { "CompanyId", "InviteeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesEmpresa_InviteeId",
                table: "ConvitesEmpresa",
                column: "InviteeId");

            migrationBuilder.CreateIndex(
                name: "IX_PeriodosContratados_InvitationId",
                table: "PeriodosContratados",
                column: "InvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_PeriodosContratados_SpaceId_DayOfWeek_StartsAt",
                table: "PeriodosContratados",
                columns: new[] { "SpaceId", "DayOfWeek", "StartsAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_VinculosEmpresa_ConvitesEmpresa_AcceptedInvitationId",
                table: "VinculosEmpresa",
                column: "AcceptedInvitationId",
                principalTable: "ConvitesEmpresa",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_VinculosEmpresa_ConvitesEmpresa_AcceptedInvitationId",
                table: "VinculosEmpresa");

            migrationBuilder.DropTable(
                name: "PeriodosContratados");

            migrationBuilder.DropTable(
                name: "ConvitesEmpresa");

            migrationBuilder.DropIndex(
                name: "IX_VinculosEmpresa_AcceptedInvitationId",
                table: "VinculosEmpresa");

            migrationBuilder.DropColumn(
                name: "AcceptedInvitationId",
                table: "VinculosEmpresa");
        }
    }
}
