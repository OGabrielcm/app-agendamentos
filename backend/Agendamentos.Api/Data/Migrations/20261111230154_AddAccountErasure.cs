using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountErasure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountErasureRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    PayloadHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RequestedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RequesterEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    DelayReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Summary = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountErasureRecords", x => x.Id);
                    table.CheckConstraint("CK_AccountErasureRecord_DelayReason", "\"DelayReason\" IS NULL OR (\"DelayReason\" = btrim(\"DelayReason\") AND length(\"DelayReason\") BETWEEN 10 AND 500)");
                    table.CheckConstraint("CK_AccountErasureRecord_Email", "length(\"RequesterEmail\") BETWEEN 3 AND 256");
                    table.CheckConstraint("CK_AccountErasureRecord_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_AccountErasureRecord_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"UserId\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000' AND \"UserId\" <> \"ActorId\"");
                    table.ForeignKey(
                        name: "FK_AccountErasureRecords_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountErasureRecords_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountErasureRecords_ActorId_CommandId",
                table: "AccountErasureRecords",
                columns: new[] { "ActorId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountErasureRecords_UserId",
                table: "AccountErasureRecords",
                column: "UserId",
                unique: true);

            // Gatilhos de imutabilidade aceitam DELETE só durante a exclusão da conta dona da linha,
            // marcada por set_config('app.account_erasure_user', ..., true) na própria transação. UPDATE segue bloqueado.
            // As comparações usam coalesce e IS NOT NULL para que a ausência da marca (NULL) nunca libere o DELETE.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_personal_expense_fact() RETURNS trigger AS $body$
                BEGIN
                  IF TG_OP = 'DELETE' AND OLD."PersonalOwnerId" IS NOT NULL AND
                     OLD."PersonalOwnerId"::text = coalesce(current_setting('app.account_erasure_user', true), '') THEN
                    RETURN OLD;
                  END IF;
                  RAISE EXCEPTION 'Personal expense facts are immutable' USING ERRCODE = '23514', CONSTRAINT = TG_ARGV[0];
                END;
                $body$ LANGUAGE plpgsql;

                CREATE OR REPLACE FUNCTION guard_customer_duplicate_review() RETURNS trigger AS $body$
                BEGIN
                  IF TG_OP = 'DELETE' THEN
                    IF OLD."Status" <> 'Pending' AND NOT (OLD."PersonalOwnerId" IS NOT NULL AND
                       OLD."PersonalOwnerId"::text = coalesce(current_setting('app.account_erasure_user', true), '')) THEN
                      RAISE EXCEPTION 'Decided customer reviews are immutable' USING ERRCODE = '23514', CONSTRAINT = 'TR_CustomerDuplicateReview_Immutable';
                    END IF;
                    RETURN OLD;
                  END IF;

                  IF OLD."Status" <> 'Pending' THEN
                    RAISE EXCEPTION 'Decided customer reviews are immutable' USING ERRCODE = '23514', CONSTRAINT = 'TR_CustomerDuplicateReview_Immutable';
                  END IF;

                  IF NEW."Status" <> 'Pending' AND (
                    NEW."FirstCustomerId" IS DISTINCT FROM OLD."FirstCustomerId" OR
                    NEW."SecondCustomerId" IS DISTINCT FROM OLD."SecondCustomerId" OR
                    NEW."Id" IS DISTINCT FROM OLD."Id" OR
                    NEW."PersonalOwnerId" IS DISTINCT FROM OLD."PersonalOwnerId" OR
                    NEW."CompanyId" IS DISTINCT FROM OLD."CompanyId" OR
                    NEW."CreatedAtUtc" IS DISTINCT FROM OLD."CreatedAtUtc" OR
                    NEW."InitialDetectedById" IS DISTINCT FROM OLD."InitialDetectedById" OR
                    NEW."EmailMatches" IS DISTINCT FROM OLD."EmailMatches" OR
                    NEW."MobileMatches" IS DISTINCT FROM OLD."MobileMatches") THEN
                    RAISE EXCEPTION 'Customer review decision cannot rewrite its evidence or context' USING ERRCODE = '23514', CONSTRAINT = 'TR_CustomerDuplicateReview_Immutable';
                  END IF;

                  RETURN NEW;
                END;
                $body$ LANGUAGE plpgsql;

                CREATE OR REPLACE FUNCTION guard_customer_identity_merge_member() RETURNS trigger AS $body$
                DECLARE
                  review_status text;
                  review_owner uuid;
                BEGIN
                  IF TG_OP = 'UPDATE' OR TG_OP = 'DELETE' THEN
                    SELECT "Status", "PersonalOwnerId" INTO review_status, review_owner
                      FROM "RevisoesClientesSemelhantes" WHERE "Id" = OLD."ReviewId";
                    IF FOUND AND review_status <> 'Pending' AND NOT (TG_OP = 'DELETE' AND review_owner IS NOT NULL AND
                       review_owner::text = coalesce(current_setting('app.account_erasure_user', true), '')) THEN
                      RAISE EXCEPTION 'Members of a decided customer review are immutable' USING ERRCODE = '23514', CONSTRAINT = 'TR_CustomerIdentityMergeMember_Immutable';
                    END IF;
                  END IF;
                  IF TG_OP = 'UPDATE' THEN
                    SELECT "Status" INTO review_status FROM "RevisoesClientesSemelhantes" WHERE "Id" = NEW."ReviewId";
                    IF FOUND AND review_status <> 'Pending' THEN
                      RAISE EXCEPTION 'Members of a decided customer review are immutable' USING ERRCODE = '23514', CONSTRAINT = 'TR_CustomerIdentityMergeMember_Immutable';
                    END IF;
                    RETURN NEW;
                  END IF;
                  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                  RETURN NEW;
                END;
                $body$ LANGUAGE plpgsql;

                CREATE FUNCTION reject_account_erasure_record_mutation() RETURNS trigger AS $body$
                BEGIN
                  RAISE EXCEPTION 'Account erasure records are append-only' USING ERRCODE = '23514', CONSTRAINT = TG_NAME;
                END;
                $body$ LANGUAGE plpgsql;
                CREATE TRIGGER "TR_AccountErasureRecord_Immutable" BEFORE UPDATE OR DELETE ON "AccountErasureRecords"
                FOR EACH ROW EXECUTE FUNCTION reject_account_erasure_record_mutation();

                -- Depois da exclusão, nenhuma escrita volta a criar ou alterar dados da conta excluída, nem a reativar.
                -- Um pedido que já tinha passado pela autenticação antes da exclusão falha aqui em vez de gravar.
                CREATE FUNCTION reject_erased_account_write() RETURNS trigger AS $body$
                DECLARE owner_id uuid;
                BEGIN
                  owner_id := (to_jsonb(NEW) ->> TG_ARGV[0])::uuid;
                  IF owner_id IS NOT NULL AND EXISTS (SELECT 1 FROM "AccountErasureRecords" WHERE "UserId" = owner_id) THEN
                    RAISE EXCEPTION 'Erased accounts cannot receive new data' USING ERRCODE = '23514', CONSTRAINT = TG_NAME;
                  END IF;
                  RETURN NEW;
                END;
                $body$ LANGUAGE plpgsql;
                CREATE TRIGGER "TR_AspNetUsers_ErasedOwner" BEFORE INSERT OR UPDATE ON "AspNetUsers"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('Id');
                CREATE TRIGGER "TR_BrowserSessions_ErasedOwner" BEFORE INSERT OR UPDATE ON "BrowserSessions"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_AccountLinks_ErasedOwner" BEFORE INSERT OR UPDATE ON "AccountLinks"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_AccountMessageJobs_ErasedOwner" BEFORE INSERT OR UPDATE ON "AccountMessageJobs"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_ClientesContextuais_ErasedOwner" BEFORE INSERT OR UPDATE ON "ClientesContextuais"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_ServicosContextuais_ErasedOwner" BEFORE INSERT OR UPDATE ON "ServicosContextuais"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_AgendamentosContextuais_ErasedOwner" BEFORE INSERT OR UPDATE ON "AgendamentosContextuais"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_PropostasMudancaAtendimento_ErasedOwner" BEFORE INSERT OR UPDATE ON "PropostasMudancaAtendimento"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_NotificationJobs_ErasedOwner" BEFORE INSERT OR UPDATE ON "NotificationJobs"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_ManualBookingReceipts_ErasedOwner" BEFORE INSERT OR UPDATE ON "ManualBookingReceipts"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_BookingFinancialSnapshots_ErasedOwner" BEFORE INSERT OR UPDATE ON "BookingFinancialSnapshots"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_RevisoesClientesSemelhantes_ErasedOwner" BEFORE INSERT OR UPDATE ON "RevisoesClientesSemelhantes"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_PersonalExpenses_ErasedOwner" BEFORE INSERT OR UPDATE ON "PersonalExpenses"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_PersonalExpensePayments_ErasedOwner" BEFORE INSERT OR UPDATE ON "PersonalExpensePayments"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                CREATE TRIGGER "TR_BloqueiosHorario_ErasedOwner" BEFORE INSERT OR UPDATE ON "BloqueiosHorario"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('OwnerId');
                CREATE TRIGGER "TR_HorariosAtendimento_ErasedOwner" BEFORE INSERT OR UPDATE ON "HorariosAtendimento"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_ConfiguracoesAgendaParticular_ErasedOwner" BEFORE INSERT OR UPDATE ON "ConfiguracoesAgendaParticular"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_ProfessionalPaymentSettings_ErasedOwner" BEFORE INSERT OR UPDATE ON "ProfessionalPaymentSettings"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_PerfisProfissionais_ErasedOwner" BEFORE INSERT OR UPDATE ON "PerfisProfissionais"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('UserId');
                CREATE TRIGGER "TR_SubscriptionPaidCycles_ErasedOwner" BEFORE INSERT OR UPDATE ON "SubscriptionPaidCycles"
                FOR EACH ROW EXECUTE FUNCTION reject_erased_account_write('PersonalOwnerId');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão apagaria os registros de exclusão de conta e reabriria a proteção dos fatos financeiros. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
