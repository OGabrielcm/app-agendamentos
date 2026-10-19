using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalExpenses : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PersonalExpenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                    AmountCents = table.Column<long>(type: "bigint", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalExpenses", x => x.Id);
                    table.UniqueConstraint("AK_PersonalExpenses_Id_PersonalOwnerId", x => new { x.Id, x.PersonalOwnerId });
                    table.CheckConstraint("CK_PersonalExpense_Amount", "\"AmountCents\" BETWEEN 1 AND 999999999999 AND \"Currency\" = 'BRL'");
                    table.CheckConstraint("CK_PersonalExpense_Author", "\"CreatedById\" = \"PersonalOwnerId\"");
                    table.CheckConstraint("CK_PersonalExpense_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PersonalOwnerId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("CK_PersonalExpense_OccurrenceDate", "\"OccurrenceDate\" BETWEEN DATE '2000-01-01' AND DATE '2099-12-31'");
                    table.CheckConstraint("CK_PersonalExpense_Text", "length(btrim(\"Category\")) > 0 AND length(btrim(\"Description\")) > 0");
                    table.ForeignKey(
                        name: "FK_PersonalExpenses_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalExpenses_AspNetUsers_PersonalOwnerId",
                        column: x => x.PersonalOwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonalExpensePayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonalOwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaidById = table.Column<Guid>(type: "uuid", nullable: false),
                    PaidAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalExpensePayments", x => x.Id);
                    table.CheckConstraint("CK_PersonalExpensePayment_Author", "\"PaidById\" = \"PersonalOwnerId\"");
                    table.CheckConstraint("CK_PersonalExpensePayment_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"ExpenseId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PersonalOwnerId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.ForeignKey(
                        name: "FK_PersonalExpensePayments_AspNetUsers_PaidById",
                        column: x => x.PaidById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalExpensePayments_PersonalExpenses_ExpenseId_Personal~",
                        columns: x => new { x.ExpenseId, x.PersonalOwnerId },
                        principalTable: "PersonalExpenses",
                        principalColumns: new[] { "Id", "PersonalOwnerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpensePayments_ExpenseId",
                table: "PersonalExpensePayments",
                column: "ExpenseId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpensePayments_ExpenseId_PersonalOwnerId",
                table: "PersonalExpensePayments",
                columns: new[] { "ExpenseId", "PersonalOwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpensePayments_PaidById",
                table: "PersonalExpensePayments",
                column: "PaidById");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpensePayments_PersonalOwnerId_CommandId",
                table: "PersonalExpensePayments",
                columns: new[] { "PersonalOwnerId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpenses_CreatedById",
                table: "PersonalExpenses",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpenses_PersonalOwnerId_CommandId",
                table: "PersonalExpenses",
                columns: new[] { "PersonalOwnerId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalExpenses_PersonalOwnerId_OccurrenceDate_Id",
                table: "PersonalExpenses",
                columns: new[] { "PersonalOwnerId", "OccurrenceDate", "Id" });

            migrationBuilder.Sql("""
                CREATE FUNCTION "guard_personal_expense_fact"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  RAISE EXCEPTION 'Personal expense facts are immutable' USING ERRCODE = '23514', CONSTRAINT = TG_ARGV[0];
                END;
                $$;

                CREATE TRIGGER "TR_PersonalExpenses_Immutable"
                  BEFORE UPDATE OR DELETE ON "PersonalExpenses"
                  FOR EACH ROW EXECUTE FUNCTION "guard_personal_expense_fact"('TR_PersonalExpenses_Immutable');
                CREATE TRIGGER "TR_PersonalExpensePayments_Immutable"
                  BEFORE UPDATE OR DELETE ON "PersonalExpensePayments"
                  FOR EACH ROW EXECUTE FUNCTION "guard_personal_expense_fact"('TR_PersonalExpensePayments_Immutable');

                CREATE FUNCTION "validate_personal_expense_payment"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NOT EXISTS (SELECT 1 FROM "PersonalExpenses" WHERE "Id" = NEW."ExpenseId" AND
                      "PersonalOwnerId" = NEW."PersonalOwnerId" AND "CreatedAtUtc" <= NEW."PaidAtUtc") THEN
                    RAISE EXCEPTION 'Payment must belong to the expense owner and follow its creation' USING ERRCODE = '23514', CONSTRAINT = 'CT_PersonalExpensePayments_Expense';
                  END IF;
                  RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "CT_PersonalExpensePayments_Expense"
                  AFTER INSERT OR UPDATE ON "PersonalExpensePayments"
                  FOR EACH ROW EXECUTE FUNCTION "validate_personal_expense_payment"();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão excluiria despesas pessoais, seus pagamentos e o histórico financeiro. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
