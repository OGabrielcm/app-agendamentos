using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalExpensePaymentPaidOn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "PaidOn",
                table: "PersonalExpensePayments",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PersonalExpensePayment_PaidOn",
                table: "PersonalExpensePayments",
                sql: "\"PaidOn\" IS NULL OR \"PaidOn\" BETWEEN DATE '2000-01-01' AND DATE '2099-12-31'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "PersonalExpensePayments" WHERE "PaidOn" IS NOT NULL) THEN
                        RAISE EXCEPTION 'A reversão apagaria a data de pagamento registrada. Use uma correção progressiva.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_PersonalExpensePayment_PaidOn",
                table: "PersonalExpensePayments");

            migrationBuilder.DropColumn(
                name: "PaidOn",
                table: "PersonalExpensePayments");
        }
    }
}
