using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AllowSignupPasswordHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_SignupState",
                table: "AspNetUsers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_SignupState",
                table: "AspNetUsers",
                sql: "(\"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NOT NULL AND \"SignupCreatedAtUtc\" IS NOT NULL AND NOT \"EmailConfirmed\" AND NOT \"CanManageUsers\") OR (NOT \"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Volta ao fluxo antigo, em que a senha só existe depois da confirmação.
            migrationBuilder.Sql("UPDATE \"AspNetUsers\" SET \"PasswordHash\" = NULL WHERE \"PendingSignup\";");
            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_SignupState",
                table: "AspNetUsers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_SignupState",
                table: "AspNetUsers",
                sql: "(\"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NOT NULL AND \"SignupCreatedAtUtc\" IS NOT NULL AND \"PasswordHash\" IS NULL AND NOT \"EmailConfirmed\" AND NOT \"CanManageUsers\") OR (NOT \"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NULL)");
        }
    }
}
