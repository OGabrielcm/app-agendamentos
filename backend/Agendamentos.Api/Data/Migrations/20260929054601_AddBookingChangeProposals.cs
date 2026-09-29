using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingChangeProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PropostasMudancaAtendimento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TimeRange = table.Column<NpgsqlRange<DateTime>>(type: "tstzrange", nullable: false, computedColumnSql: "tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", stored: true),
                    OriginalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OriginalStartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    OriginalEndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    OriginalStartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OriginalEndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropostasMudancaAtendimento", x => x.Id);
                    table.CheckConstraint("CK_PropostaAtendimento_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_PropostaAtendimento_Espaco", "(\"CompanyId\" IS NULL AND \"SpaceId\" IS NULL AND \"PersonalOwnerId\" = \"ProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"SpaceId\" IS NOT NULL)");
                    table.CheckConstraint("CK_PropostaAtendimento_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");
                    table.CheckConstraint("CK_PropostaAtendimento_Status", "\"Status\" IN ('Pending','Accepted','Rejected','Expired','Invalidated')");
                    table.CheckConstraint("CK_PropostaAtendimento_Validade", "\"CreatedAtUtc\" < \"ExpiresAtUtc\" AND \"ExpiresAtUtc\" <= \"StartsAtUtc\" AND \"ExpiresAtUtc\" <= \"OriginalStartsAtUtc\"");
                    table.ForeignKey(
                        name: "FK_PropostasMudancaAtendimento_AgendamentosContextuais_Booking~",
                        column: x => x.BookingId,
                        principalTable: "AgendamentosContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasMudancaAtendimento_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasMudancaAtendimento_AspNetUsers_ProfessionalId",
                        column: x => x.ProfessionalId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasMudancaAtendimento_ClientesContextuais_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasMudancaAtendimento_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PropostasMudancaAtendimento_EspacosEmpresa_SpaceId",
                        column: x => x.SpaceId,
                        principalTable: "EspacosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_BookingId",
                table: "PropostasMudancaAtendimento",
                column: "BookingId",
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_CompanyId_CreatedAtUtc",
                table: "PropostasMudancaAtendimento",
                columns: new[] { "CompanyId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_CustomerId",
                table: "PropostasMudancaAtendimento",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_PersonalOwnerId_CreatedAtUtc",
                table: "PropostasMudancaAtendimento",
                columns: new[] { "PersonalOwnerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_ProfessionalId",
                table: "PropostasMudancaAtendimento",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_SpaceId",
                table: "PropostasMudancaAtendimento",
                column: "SpaceId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_Status_ExpiresAtUtc",
                table: "PropostasMudancaAtendimento",
                columns: new[] { "Status", "ExpiresAtUtc" });

            migrationBuilder.Sql("""
                ALTER TABLE "PropostasMudancaAtendimento"
                  ADD CONSTRAINT "excl_proposta_profissional"
                  EXCLUDE USING gist ("ProfessionalId" WITH =, "TimeRange" WITH &&)
                  WHERE ("Status" = 'Pending');
                ALTER TABLE "PropostasMudancaAtendimento"
                  ADD CONSTRAINT "excl_proposta_espaco"
                  EXCLUDE USING gist ("SpaceId" WITH =, "TimeRange" WITH &&)
                  WHERE ("SpaceId" IS NOT NULL AND "Status" = 'Pending');
                ALTER TABLE "PropostasMudancaAtendimento"
                  ADD CONSTRAINT "excl_proposta_cliente_empresa"
                  EXCLUDE USING gist ("CompanyId" WITH =, "CustomerId" WITH =, "TimeRange" WITH &&)
                  WHERE ("CompanyId" IS NOT NULL AND "Status" = 'Pending');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "A reversão apagaria propostas e decisões dos clientes. Corrija para frente ou restaure um backup validado.");
        }
    }
}
