using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddPendingSignup : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AccountMessageAttempts_AccountMessageJobs_JobId",
                table: "AccountMessageAttempts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AccountMessageJob_Kind",
                table: "AccountMessageJobs");

            migrationBuilder.AddColumn<bool>(
                name: "PendingSignup",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "PrivacyAcceptedAtUtc",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyNoticeVersion",
                table: "AspNetUsers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SignupCreatedAtUtc",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SignupRequestedAtUtc",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "AccountMessageAttempts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "VerificacaoEmail");

            migrationBuilder.Sql("""
                UPDATE "AccountMessageAttempts" AS attempt
                SET "Kind" = job."Kind"
                FROM "AccountMessageJobs" AS job WHERE job."Id" = attempt."JobId";
                """);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AccountMessageJobs_Id_Kind",
                table: "AccountMessageJobs",
                columns: new[] { "Id", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_PendingSignup_SignupRequestedAtUtc",
                table: "AspNetUsers",
                columns: new[] { "PendingSignup", "SignupRequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_SignupCreatedAtUtc",
                table: "AspNetUsers",
                column: "SignupCreatedAtUtc");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_PrivacyConsent",
                table: "AspNetUsers",
                sql: "(\"PrivacyNoticeVersion\" IS NULL) = (\"PrivacyAcceptedAtUtc\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_SignupInvitation",
                table: "AspNetUsers",
                sql: "NOT (\"PendingInvitation\" AND \"PendingSignup\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_SignupState",
                table: "AspNetUsers",
                sql: "(\"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NOT NULL AND \"SignupCreatedAtUtc\" IS NOT NULL AND \"PasswordHash\" IS NULL AND NOT \"EmailConfirmed\" AND NOT \"CanManageUsers\") OR (NOT \"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AccountMessageJob_Kind",
                table: "AccountMessageJobs",
                sql: "\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','SenhaAlterada','ConfirmacaoCadastro','AvisoCadastroExistente')");

            migrationBuilder.CreateIndex(
                name: "IX_AccountMessageAttempts_JobId_Kind",
                table: "AccountMessageAttempts",
                columns: new[] { "JobId", "Kind" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_AccountMessageAttempt_LinkKind",
                table: "AccountMessageAttempts",
                sql: "(\"Kind\" IN ('SenhaAlterada','AvisoCadastroExistente') AND \"AccountLinkId\" IS NULL) OR (\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','ConfirmacaoCadastro') AND \"AccountLinkId\" IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountMessageAttempts_AccountMessageJobs_JobId_Kind",
                table: "AccountMessageAttempts",
                columns: new[] { "JobId", "Kind" },
                principalTable: "AccountMessageJobs",
                principalColumns: new[] { "Id", "Kind" },
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_signup_creation_timestamp() RETURNS trigger AS $body$
                BEGIN
                    IF OLD."SignupCreatedAtUtc" IS NOT NULL AND NEW."SignupCreatedAtUtc" IS DISTINCT FROM OLD."SignupCreatedAtUtc" THEN
                        RAISE EXCEPTION 'Signup creation timestamp is immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $body$ LANGUAGE plpgsql;
                CREATE TRIGGER guard_signup_creation_timestamp BEFORE UPDATE ON "AspNetUsers"
                FOR EACH ROW EXECUTE FUNCTION guard_signup_creation_timestamp();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão apagaria o estado e as provas de aceite de cadastro. Corrija para frente ou restaure um backup validado.");
        }
    }
}
