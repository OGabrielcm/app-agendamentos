using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReceiptPaymentDetailsAndPixKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "DiscountCents",
                table: "ManualBookingReceipts",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "ManualBookingReceipts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProfessionalPaymentSettings",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PixKey = table.Column<string>(type: "character varying(77)", maxLength: 77, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfessionalPaymentSettings", x => x.UserId);
                    table.CheckConstraint("CK_PaymentSettings_PixKey", "\"PixKey\" IS NULL OR (length(\"PixKey\") BETWEEN 1 AND 77 AND \"PixKey\" = btrim(\"PixKey\"))");
                    table.ForeignKey(
                        name: "FK_ProfessionalPaymentSettings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ManualReceipt_Discount",
                table: "ManualBookingReceipts",
                sql: "\"DiscountCents\" >= 0 AND \"DiscountCents\" < \"PriceCents\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ManualReceipt_PaymentMethod",
                table: "ManualBookingReceipts",
                sql: "\"PaymentMethod\" IS NULL OR \"PaymentMethod\" IN ('Pix', 'Credito', 'Debito', 'Dinheiro')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "ManualBookingReceipts" WHERE "PaymentMethod" IS NOT NULL OR "DiscountCents" <> 0)
                        OR EXISTS (SELECT 1 FROM "ProfessionalPaymentSettings") THEN
                        RAISE EXCEPTION 'A reversão apagaria forma de pagamento, desconto ou chave Pix registrados. Use uma correção progressiva.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "ProfessionalPaymentSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ManualReceipt_Discount",
                table: "ManualBookingReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ManualReceipt_PaymentMethod",
                table: "ManualBookingReceipts");

            migrationBuilder.DropColumn(
                name: "DiscountCents",
                table: "ManualBookingReceipts");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "ManualBookingReceipts");
        }
    }
}
