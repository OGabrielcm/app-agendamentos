using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddCustomerDuplicateReviews : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RevisoesClientesSemelhantes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    FirstCustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    SecondCustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmailMatches = table.Column<bool>(type: "boolean", nullable: false),
                    MobileMatches = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    InitialDetectedById = table.Column<Guid>(type: "uuid", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedById = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevisoesClientesSemelhantes", x => x.Id);
                    table.CheckConstraint("CK_RevisaoClientes_Coincidencia", "\"EmailMatches\" OR \"MobileMatches\"");
                    table.CheckConstraint("CK_RevisaoClientes_Decisao", "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL) OR (\"Status\" = 'Different' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" >= \"CreatedAtUtc\")");
                    table.CheckConstraint("CK_RevisaoClientes_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
                    table.CheckConstraint("CK_RevisaoClientes_Par", "\"FirstCustomerId\" < \"SecondCustomerId\"");
                    table.ForeignKey(
                        name: "FK_RevisoesClientesSemelhantes_AspNetUsers_DecidedById",
                        column: x => x.DecidedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RevisoesClientesSemelhantes_AspNetUsers_InitialDetectedById",
                        column: x => x.InitialDetectedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RevisoesClientesSemelhantes_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RevisoesClientesSemelhantes_ClientesContextuais_FirstCustom~",
                        column: x => x.FirstCustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RevisoesClientesSemelhantes_ClientesContextuais_SecondCusto~",
                        column: x => x.SecondCustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RevisoesClientesSemelhantes_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_CompanyId_FirstCustomerId_Secon~",
                table: "RevisoesClientesSemelhantes",
                columns: new[] { "CompanyId", "FirstCustomerId", "SecondCustomerId" },
                unique: true,
                filter: "\"CompanyId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_CompanyId_Status_CreatedAtUtc_Id",
                table: "RevisoesClientesSemelhantes",
                columns: new[] { "CompanyId", "Status", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_DecidedById",
                table: "RevisoesClientesSemelhantes",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_FirstCustomerId",
                table: "RevisoesClientesSemelhantes",
                column: "FirstCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_InitialDetectedById",
                table: "RevisoesClientesSemelhantes",
                column: "InitialDetectedById");

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_PersonalOwnerId_FirstCustomerId~",
                table: "RevisoesClientesSemelhantes",
                columns: new[] { "PersonalOwnerId", "FirstCustomerId", "SecondCustomerId" },
                unique: true,
                filter: "\"PersonalOwnerId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_PersonalOwnerId_Status_CreatedA~",
                table: "RevisoesClientesSemelhantes",
                columns: new[] { "PersonalOwnerId", "Status", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_RevisoesClientesSemelhantes_SecondCustomerId",
                table: "RevisoesClientesSemelhantes",
                column: "SecondCustomerId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão excluiria revisões de clientes. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
