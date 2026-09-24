using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddContextServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ModoCatalogo",
                table: "Empresas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Centralizado");

            migrationBuilder.CreateTable(
                name: "ServicosContextuais",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProfessionalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServicosContextuais", x => x.Id);
                    table.CheckConstraint("CK_ServicoContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_ServicoContextual_Duracao", "\"DurationMinutes\" BETWEEN 1 AND 1439");
                    table.CheckConstraint("CK_ServicoContextual_Nome", "length(btrim(\"Name\")) > 0");
                    table.CheckConstraint("CK_ServicoContextual_Preco", "\"Price\" >= 0");
                    table.CheckConstraint("CK_ServicoContextual_Profissional", "\"ProfessionalOwnerId\" IS NULL OR \"CompanyId\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ServicosContextuais_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServicosContextuais_AspNetUsers_ProfessionalOwnerId",
                        column: x => x.ProfessionalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServicosContextuais_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Empresa_ModoCatalogo",
                table: "Empresas",
                sql: "\"ModoCatalogo\" IN ('Centralizado', 'PorProfissional')");

            migrationBuilder.CreateIndex(
                name: "IX_ServicosContextuais_CompanyId_ProfessionalOwnerId_Name",
                table: "ServicosContextuais",
                columns: new[] { "CompanyId", "ProfessionalOwnerId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ServicosContextuais_PersonalOwnerId_Name",
                table: "ServicosContextuais",
                columns: new[] { "PersonalOwnerId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ServicosContextuais_ProfessionalOwnerId",
                table: "ServicosContextuais",
                column: "ProfessionalOwnerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServicosContextuais");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Empresa_ModoCatalogo",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "ModoCatalogo",
                table: "Empresas");
        }
    }
}
