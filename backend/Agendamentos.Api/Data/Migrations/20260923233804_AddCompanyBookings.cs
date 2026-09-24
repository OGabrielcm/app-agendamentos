using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyBookings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowCustomerOverlap",
                table: "Empresas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "CancellationNoticeHours",
                table: "Empresas",
                type: "integer",
                nullable: false,
                defaultValue: 12);

            migrationBuilder.AddColumn<bool>(
                name: "AllowCustomerOverlap",
                table: "AgendamentosContextuais",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Empresa_PrazoCancelamento",
                table: "Empresas",
                sql: "\"CancellationNoticeHours\" BETWEEN 0 AND 168");

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_CompanyId_CustomerId_Date",
                table: "AgendamentosContextuais",
                columns: new[] { "CompanyId", "CustomerId", "Date" });

            migrationBuilder.Sql("""
                ALTER TABLE "AgendamentosContextuais"
                  ADD CONSTRAINT "excl_v2_cliente_empresa"
                  EXCLUDE USING gist ("CompanyId" WITH =, "CustomerId" WITH =, "TimeRange" WITH &&)
                  WHERE ("CompanyId" IS NOT NULL AND "Status" <> 'Cancelado' AND "AllowCustomerOverlap" = false);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE \"AgendamentosContextuais\" DROP CONSTRAINT \"excl_v2_cliente_empresa\";");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Empresa_PrazoCancelamento",
                table: "Empresas");

            migrationBuilder.DropIndex(
                name: "IX_AgendamentosContextuais_CompanyId_CustomerId_Date",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "AllowCustomerOverlap",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "CancellationNoticeHours",
                table: "Empresas");

            migrationBuilder.DropColumn(
                name: "AllowCustomerOverlap",
                table: "AgendamentosContextuais");
        }
    }
}
