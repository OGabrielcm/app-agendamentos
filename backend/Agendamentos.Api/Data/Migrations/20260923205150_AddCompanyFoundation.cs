using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "AuditEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Empresas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    LimiteEspacos = table.Column<int>(type: "integer", nullable: false, defaultValue: 5),
                    AssinaturaAtiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Empresas", x => x.Id);
                    table.CheckConstraint("CK_Empresa_LimiteEspacos", "\"LimiteEspacos\" IN (5, 10, 20)");
                    table.CheckConstraint("CK_Empresa_Nome", "length(btrim(\"Nome\")) > 0");
                    table.ForeignKey(
                        name: "FK_Empresas_AspNetUsers_ProprietarioId",
                        column: x => x.ProprietarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EspacosEmpresa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EspacosEmpresa", x => x.Id);
                    table.CheckConstraint("CK_EspacoEmpresa_Nome", "length(btrim(\"Nome\")) > 0");
                    table.ForeignKey(
                        name: "FK_EspacosEmpresa_Empresas_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VinculosEmpresa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Papel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VinculosEmpresa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VinculosEmpresa_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VinculosEmpresa_Empresas_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PermissoesVinculo",
                columns: table => new
                {
                    VinculoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Funcao = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ConcedidaPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConcedidaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PermissoesVinculo", x => new { x.VinculoId, x.Funcao });
                    table.ForeignKey(
                        name: "FK_PermissoesVinculo_AspNetUsers_ConcedidaPorId",
                        column: x => x.ConcedidaPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PermissoesVinculo_VinculosEmpresa_VinculoId",
                        column: x => x.VinculoId,
                        principalTable: "VinculosEmpresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_EmpresaId_OccurredAt",
                table: "AuditEvents",
                columns: new[] { "EmpresaId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Empresas_ProprietarioId",
                table: "Empresas",
                column: "ProprietarioId");

            migrationBuilder.CreateIndex(
                name: "IX_EspacosEmpresa_EmpresaId_Ativo",
                table: "EspacosEmpresa",
                columns: new[] { "EmpresaId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_PermissoesVinculo_ConcedidaPorId",
                table: "PermissoesVinculo",
                column: "ConcedidaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_VinculosEmpresa_EmpresaId_UsuarioId",
                table: "VinculosEmpresa",
                columns: new[] { "EmpresaId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VinculosEmpresa_UsuarioId",
                table: "VinculosEmpresa",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EspacosEmpresa");

            migrationBuilder.DropTable(
                name: "PermissoesVinculo");

            migrationBuilder.DropTable(
                name: "VinculosEmpresa");

            migrationBuilder.DropTable(
                name: "Empresas");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_EmpresaId_OccurredAt",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "AuditEvents");
        }
    }
}
