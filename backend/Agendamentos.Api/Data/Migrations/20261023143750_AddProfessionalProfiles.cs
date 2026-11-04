using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfessionalProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PerfisProfissionais",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Profession = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PerfisProfissionais", x => x.UserId);
                    table.CheckConstraint("CK_PerfilProfissional_Profissao", "\"Profession\" IS NULL OR (length(\"Profession\") BETWEEN 1 AND 60 AND \"Profession\" = btrim(\"Profession\"))");
                    table.ForeignKey(
                        name: "FK_PerfisProfissionais_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "PerfisProfissionais") THEN
                        RAISE EXCEPTION 'A reversão apagaria a profissão registrada. Use uma correção progressiva.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "PerfisProfissionais");
        }
    }
}
