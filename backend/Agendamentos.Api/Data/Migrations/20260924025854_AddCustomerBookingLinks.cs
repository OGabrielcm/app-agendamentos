using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerBookingLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancellationNote",
                table: "AgendamentosContextuais",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CancelledByCustomer",
                table: "AgendamentosContextuais",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CustomerLinkHash",
                table: "AgendamentosContextuais",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_CustomerLinkHash",
                table: "AgendamentosContextuais",
                column: "CustomerLinkHash",
                unique: true,
                filter: "\"CustomerLinkHash\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AgendamentosContextuais_CustomerLinkHash",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "CancellationNote",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "CancelledByCustomer",
                table: "AgendamentosContextuais");

            migrationBuilder.DropColumn(
                name: "CustomerLinkHash",
                table: "AgendamentosContextuais");
        }
    }
}
