using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyMembershipExits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SolicitacoesSaidaVinculo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    DesiredExitDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedById = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitacoesSaidaVinculo", x => x.Id);
                    table.CheckConstraint("CK_SaidaVinculo_Estado", "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL AND \"CompletedAtUtc\" IS NULL) OR (\"Status\" IN ('Approved', 'Declined') AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"CompletedAtUtc\" IS NULL) OR (\"Status\" = 'Completed' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"CompletedAtUtc\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_SolicitacoesSaidaVinculo_AspNetUsers_DecidedById",
                        column: x => x.DecidedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SolicitacoesSaidaVinculo_VinculosEmpresa_MembershipId",
                        column: x => x.MembershipId,
                        principalTable: "VinculosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SolicitacoesSaidaVinculo_DecidedById",
                table: "SolicitacoesSaidaVinculo",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_SolicitacoesSaidaVinculo_MembershipId",
                table: "SolicitacoesSaidaVinculo",
                column: "MembershipId",
                unique: true,
                filter: "\"Status\" IN ('Pending', 'Approved')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "A reversão apagaria o histórico das solicitações de saída. Corrija para frente ou restaure um backup validado.");
        }
    }
}
