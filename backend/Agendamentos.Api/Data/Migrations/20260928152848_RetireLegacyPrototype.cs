using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RetireLegacyPrototype : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Prestadores_PrestadorId",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Agendamentos");

            migrationBuilder.DropTable(
                name: "ServicoDisponibilidades");

            migrationBuilder.DropTable(
                name: "Clientes");

            migrationBuilder.DropTable(
                name: "Prestadores");

            migrationBuilder.DropTable(
                name: "Servicos");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_PrestadorId",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Usuario_PapelVinculo",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "Papel",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "PrestadorId",
                table: "AspNetUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Papel",
                table: "AspNetUsers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Atendente");

            migrationBuilder.AddColumn<Guid>(
                name: "PrestadorId",
                table: "AspNetUsers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Clientes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    Nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Telefone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clientes", x => x.Id);
                    table.CheckConstraint("CK_Cliente_Nome", "length(btrim(\"Nome\")) > 0");
                    table.CheckConstraint("CK_Cliente_Telefone", "length(btrim(\"Telefone\")) > 0");
                });

            migrationBuilder.CreateTable(
                name: "Prestadores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    Nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Prestadores", x => x.Id);
                    table.CheckConstraint("CK_Prestador_Nome", "length(btrim(\"Nome\")) > 0");
                });

            migrationBuilder.CreateTable(
                name: "Servicos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    DuracaoMinutos = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Preco = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    RequerPrestador = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Servicos", x => x.Id);
                    table.CheckConstraint("CK_Servico_Duracao", "\"DuracaoMinutos\" BETWEEN 1 AND 1439");
                    table.CheckConstraint("CK_Servico_Nome", "length(btrim(\"Nome\")) > 0");
                    table.CheckConstraint("CK_Servico_Preco", "\"Preco\" IS NULL OR \"Preco\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Agendamentos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    FaixaHorario = table.Column<NpgsqlRange<DateTime>>(type: "tsrange", nullable: false, computedColumnSql: "tsrange((\"Data\" + \"HoraInicio\")::timestamp, (\"Data\" + \"HoraFim\")::timestamp, '[)')", stored: true),
                    HoraFim = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    HoraInicio = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    PrestadorId = table.Column<Guid>(type: "uuid", nullable: true),
                    ServicoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Agendamentos", x => x.Id);
                    table.CheckConstraint("CK_Agendamento_Intervalo", "\"HoraInicio\" < \"HoraFim\"");
                    table.CheckConstraint("CK_Agendamento_Minutos", "EXTRACT(SECOND FROM \"HoraInicio\") = 0 AND EXTRACT(SECOND FROM \"HoraFim\") = 0");
                    table.CheckConstraint("CK_Agendamento_Status", "\"Status\" IN ('Agendado', 'Cancelado', 'Concluido')");
                    table.ForeignKey(
                        name: "FK_Agendamentos_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Agendamentos_Prestadores_PrestadorId",
                        column: x => x.PrestadorId,
                        principalTable: "Prestadores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Agendamentos_Servicos_ServicoId",
                        column: x => x.ServicoId,
                        principalTable: "Servicos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServicoDisponibilidades",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    DiaSemana = table.Column<int>(type: "integer", nullable: false),
                    HorarioAbertura = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    HorarioFechamento = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    ServicoId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServicoDisponibilidades", x => x.Id);
                    table.CheckConstraint("CK_Disponibilidade_Dia", "\"DiaSemana\" BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_Disponibilidade_Janela", "\"HorarioAbertura\" < \"HorarioFechamento\"");
                    table.CheckConstraint("CK_Disponibilidade_Minutos", "EXTRACT(SECOND FROM \"HorarioAbertura\") = 0 AND EXTRACT(SECOND FROM \"HorarioFechamento\") = 0");
                    table.ForeignKey(
                        name: "FK_ServicoDisponibilidades_Servicos_ServicoId",
                        column: x => x.ServicoId,
                        principalTable: "Servicos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_PrestadorId",
                table: "AspNetUsers",
                column: "PrestadorId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Usuario_PapelVinculo",
                table: "AspNetUsers",
                sql: "(\"Papel\" = 'Atendente' AND \"PrestadorId\" IS NULL) OR (\"Papel\" = 'Prestador' AND \"PrestadorId\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_ClienteId",
                table: "Agendamentos",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_Data_PrestadorId",
                table: "Agendamentos",
                columns: new[] { "Data", "PrestadorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_PrestadorId",
                table: "Agendamentos",
                column: "PrestadorId");

            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_ServicoId",
                table: "Agendamentos",
                column: "ServicoId");

            migrationBuilder.CreateIndex(
                name: "IX_ServicoDisponibilidades_ServicoId_DiaSemana",
                table: "ServicoDisponibilidades",
                columns: new[] { "ServicoId", "DiaSemana" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Prestadores_PrestadorId",
                table: "AspNetUsers",
                column: "PrestadorId",
                principalTable: "Prestadores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
