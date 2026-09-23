using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddContextCustomers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClientesContextuais",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    RegisteredById = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Mobile = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientesContextuais", x => x.Id);
                    table.CheckConstraint("CK_ClienteContextual_Celular", "length(btrim(\"Mobile\")) > 0");
                    table.CheckConstraint("CK_ClienteContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_ClienteContextual_Email", "length(btrim(\"Email\")) > 0");
                    table.CheckConstraint("CK_ClienteContextual_Nome", "length(btrim(\"Name\")) > 0");
                    table.ForeignKey(
                        name: "FK_ClientesContextuais_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientesContextuais_AspNetUsers_RegisteredById",
                        column: x => x.RegisteredById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientesContextuais_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClientesContextuais_CompanyId_Name",
                table: "ClientesContextuais",
                columns: new[] { "CompanyId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ClientesContextuais_PersonalOwnerId_Name",
                table: "ClientesContextuais",
                columns: new[] { "PersonalOwnerId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ClientesContextuais_RegisteredById",
                table: "ClientesContextuais",
                column: "RegisteredById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClientesContextuais");
        }
    }
}
