using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    public partial class AddCustomerIdentityMerges : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SurvivorCustomerId",
                table: "RevisoesClientesSemelhantes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "NameSourceCustomerId",
                table: "RevisoesClientesSemelhantes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EmailSourceCustomerId",
                table: "RevisoesClientesSemelhantes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MobileSourceCustomerId",
                table: "RevisoesClientesSemelhantes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ActiveSourceCustomerId",
                table: "RevisoesClientesSemelhantes",
                type: "uuid",
                nullable: true);

            migrationBuilder.DropCheckConstraint(
                name: "CK_RevisaoClientes_Decisao",
                table: "RevisoesClientesSemelhantes");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RevisaoClientes_Decisao",
                table: "RevisoesClientesSemelhantes",
                sql: "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR (\"Status\" = 'Different' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" >= \"CreatedAtUtc\" AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR (\"Status\" = 'Merged' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" >= \"CreatedAtUtc\" AND \"SurvivorCustomerId\" IS NOT NULL AND \"NameSourceCustomerId\" IS NOT NULL AND \"EmailSourceCustomerId\" IS NOT NULL AND \"MobileSourceCustomerId\" IS NOT NULL AND \"ActiveSourceCustomerId\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RevisaoClientes_UnificacaoEscolhas",
                table: "RevisoesClientesSemelhantes",
                sql: "(\"Status\" <> 'Merged' AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR (\"Status\" = 'Merged' AND \"SurvivorCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"NameSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"EmailSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"MobileSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"ActiveSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\"))");

            migrationBuilder.AddColumn<Guid>(
                name: "IdentityCustomerId",
                table: "AgendamentosContextuais",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("UPDATE \"AgendamentosContextuais\" SET \"IdentityCustomerId\" = \"CustomerId\";");

            migrationBuilder.AlterColumn<Guid>(
                name: "IdentityCustomerId",
                table: "AgendamentosContextuais",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IdentityCustomerId",
                table: "PropostasMudancaAtendimento",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("UPDATE \"PropostasMudancaAtendimento\" SET \"IdentityCustomerId\" = \"CustomerId\";");

            migrationBuilder.AlterColumn<Guid>(
                name: "IdentityCustomerId",
                table: "PropostasMudancaAtendimento",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "CustomerIdentityMergeMember",
                columns: table => new
                {
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerIdentityMergeMember", x => x.CustomerId);
                    table.CheckConstraint("CK_CustomerIdentityMergeMember_Role", "\"Role\" IN ('Source', 'Survivor')");
                    table.ForeignKey(
                        name: "FK_CustomerIdentityMergeMember_ClientesContextuais_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ClientesContextuais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerIdentityMergeMember_RevisoesClientesSemelhantes_ReviewId",
                        column: x => x.ReviewId,
                        principalTable: "RevisoesClientesSemelhantes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerIdentityMergeMember_ReviewId_Role",
                table: "CustomerIdentityMergeMember",
                columns: new[] { "ReviewId", "Role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosContextuais_IdentityCustomerId",
                table: "AgendamentosContextuais",
                column: "IdentityCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_PropostasMudancaAtendimento_IdentityCustomerId",
                table: "PropostasMudancaAtendimento",
                column: "IdentityCustomerId");

            migrationBuilder.AddForeignKey(
                name: "FK_AgendamentosContextuais_ClientesContextuais_IdentityCustomerId",
                table: "AgendamentosContextuais",
                column: "IdentityCustomerId",
                principalTable: "ClientesContextuais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PropostasMudancaAtendimento_ClientesContextuais_IdentityCustomerId",
                table: "PropostasMudancaAtendimento",
                column: "IdentityCustomerId",
                principalTable: "ClientesContextuais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("ALTER TABLE \"AgendamentosContextuais\" DROP CONSTRAINT \"excl_v2_cliente_empresa\";");
            migrationBuilder.Sql("ALTER TABLE \"PropostasMudancaAtendimento\" DROP CONSTRAINT \"excl_proposta_cliente_empresa\";");

            migrationBuilder.Sql("""
                ALTER TABLE "AgendamentosContextuais"
                  ADD CONSTRAINT "excl_v2_cliente_empresa"
                  EXCLUDE USING gist ("CompanyId" WITH =, "IdentityCustomerId" WITH =, "TimeRange" WITH &&)
                  WHERE ("CompanyId" IS NOT NULL AND "Status" <> 'Cancelado' AND "AllowCustomerOverlap" = false);
                ALTER TABLE "PropostasMudancaAtendimento"
                  ADD CONSTRAINT "excl_proposta_cliente_empresa"
                  EXCLUDE USING gist ("CompanyId" WITH =, "IdentityCustomerId" WITH =, "TimeRange" WITH &&)
                  WHERE ("CompanyId" IS NOT NULL AND "Status" = 'Pending');
                """);

            migrationBuilder.Sql("""
                CREATE FUNCTION "guard_customer_duplicate_review"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF TG_OP = 'DELETE' THEN
                    IF OLD."Status" <> 'Pending' THEN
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
                $$;

                CREATE TRIGGER "TR_CustomerDuplicateReview_Immutable"
                  BEFORE UPDATE OR DELETE ON "RevisoesClientesSemelhantes"
                  FOR EACH ROW EXECUTE FUNCTION "guard_customer_duplicate_review"();

                CREATE FUNCTION "guard_customer_identity_merge_member"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                  review_status text;
                BEGIN
                  IF TG_OP = 'UPDATE' OR TG_OP = 'DELETE' THEN
                    SELECT "Status" INTO review_status FROM "RevisoesClientesSemelhantes" WHERE "Id" = OLD."ReviewId";
                    IF FOUND AND review_status <> 'Pending' THEN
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
                $$;

                CREATE TRIGGER "TR_CustomerIdentityMergeMember_Immutable"
                  BEFORE INSERT OR UPDATE OR DELETE ON "CustomerIdentityMergeMember"
                  FOR EACH ROW EXECUTE FUNCTION "guard_customer_identity_merge_member"();

                CREATE FUNCTION "guard_customer_identity_context_change"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF (NEW."PersonalOwnerId" IS DISTINCT FROM OLD."PersonalOwnerId" OR
                      NEW."CompanyId" IS DISTINCT FROM OLD."CompanyId") AND
                     (EXISTS (SELECT 1 FROM "CustomerIdentityMergeMember" WHERE "CustomerId" = OLD."Id") OR
                      EXISTS (SELECT 1 FROM "RevisoesClientesSemelhantes" WHERE
                        "FirstCustomerId" = OLD."Id" OR "SecondCustomerId" = OLD."Id")) THEN
                    RAISE EXCEPTION 'Context of a customer referenced by an identity review cannot change' USING ERRCODE = '23514', CONSTRAINT = 'TR_CustomerIdentityMergeMember_Context';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_CustomerIdentity_ContextImmutable"
                  BEFORE UPDATE OF "PersonalOwnerId", "CompanyId" ON "ClientesContextuais"
                  FOR EACH ROW EXECUTE FUNCTION "guard_customer_identity_context_change"();

                CREATE FUNCTION "guard_historical_customer_reference"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NEW."CustomerId" IS DISTINCT FROM OLD."CustomerId" THEN
                    RAISE EXCEPTION 'Historical customer references are immutable' USING ERRCODE = '23514', CONSTRAINT = 'TR_HistoricalCustomerReference_Immutable';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_AgendamentosContextuais_HistoricalCustomer"
                  BEFORE UPDATE OF "CustomerId" ON "AgendamentosContextuais"
                  FOR EACH ROW EXECUTE FUNCTION "guard_historical_customer_reference"();
                CREATE TRIGGER "TR_PropostasMudancaAtendimento_HistoricalCustomer"
                  BEFORE UPDATE OF "CustomerId" ON "PropostasMudancaAtendimento"
                  FOR EACH ROW EXECUTE FUNCTION "guard_historical_customer_reference"();

                CREATE FUNCTION "resolve_customer_identity"(target_customer_id uuid) RETURNS uuid
                LANGUAGE plpgsql AS $$
                DECLARE
                  resolved_customer_id uuid;
                  member_role text;
                  review_status text;
                  survivor_customer_id uuid;
                BEGIN
                  SELECT m."Role", r."Status", r."SurvivorCustomerId"
                    INTO member_role, review_status, survivor_customer_id
                    FROM "CustomerIdentityMergeMember" AS m
                    JOIN "RevisoesClientesSemelhantes" AS r ON r."Id" = m."ReviewId"
                   WHERE m."CustomerId" = target_customer_id;
                  IF NOT FOUND THEN RETURN target_customer_id; END IF;
                  IF review_status <> 'Merged' THEN
                    RAISE EXCEPTION 'Identity member is not backed by a merged review' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Decision';
                  END IF;
                  IF member_role = 'Source' THEN
                    resolved_customer_id := survivor_customer_id;
                  ELSIF member_role = 'Survivor' THEN
                    resolved_customer_id := target_customer_id;
                  ELSE
                    RAISE EXCEPTION 'Invalid customer identity member role' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Role';
                  END IF;
                  RETURN resolved_customer_id;
                END;
                $$;

                CREATE FUNCTION "validate_customer_identity_projection"(
                  target_customer_id uuid,
                  identity_customer_id uuid,
                  personal_owner_id uuid,
                  company_id uuid) RETURNS void
                LANGUAGE plpgsql AS $$
                DECLARE
                  resolved_customer_id uuid;
                  actual_personal_owner_id uuid;
                  actual_company_id uuid;
                BEGIN
                  SELECT "PersonalOwnerId", "CompanyId"
                    INTO actual_personal_owner_id, actual_company_id
                    FROM "ClientesContextuais" WHERE "Id" = target_customer_id;
                  IF NOT FOUND OR actual_personal_owner_id IS DISTINCT FROM personal_owner_id OR
                     actual_company_id IS DISTINCT FROM company_id THEN
                    RAISE EXCEPTION 'Customer reference crosses its booking or proposal context' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentity_ProjectionContext';
                  END IF;

                  resolved_customer_id := "resolve_customer_identity"(target_customer_id);
                  IF identity_customer_id IS DISTINCT FROM resolved_customer_id THEN
                    RAISE EXCEPTION 'Customer identity projection does not match the persisted merge decision' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentity_Projection';
                  END IF;

                  SELECT "PersonalOwnerId", "CompanyId"
                    INTO actual_personal_owner_id, actual_company_id
                    FROM "ClientesContextuais" WHERE "Id" = identity_customer_id;
                  IF NOT FOUND OR actual_personal_owner_id IS DISTINCT FROM personal_owner_id OR
                     actual_company_id IS DISTINCT FROM company_id THEN
                    RAISE EXCEPTION 'Identity target crosses its booking or proposal context' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentity_ProjectionContext';
                  END IF;
                END;
                $$;

                CREATE FUNCTION "validate_customer_booking_identity_projection"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                  booking_row "AgendamentosContextuais"%ROWTYPE;
                BEGIN
                  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                  SELECT * INTO booking_row FROM "AgendamentosContextuais" WHERE "Id" = NEW."Id";
                  IF NOT FOUND THEN RETURN NEW; END IF;
                  PERFORM "validate_customer_identity_projection"(
                    booking_row."CustomerId", booking_row."IdentityCustomerId",
                    booking_row."PersonalOwnerId", booking_row."CompanyId");
                  RETURN NEW;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "CT_AgendamentosContextuais_IdentityProjection"
                  AFTER INSERT OR UPDATE ON "AgendamentosContextuais"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_customer_booking_identity_projection"();

                CREATE FUNCTION "validate_customer_proposal_identity_projection"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                  proposal_row "PropostasMudancaAtendimento"%ROWTYPE;
                BEGIN
                  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                  SELECT * INTO proposal_row FROM "PropostasMudancaAtendimento" WHERE "Id" = NEW."Id";
                  IF NOT FOUND THEN RETURN NEW; END IF;
                  PERFORM "validate_customer_identity_projection"(
                    proposal_row."CustomerId", proposal_row."IdentityCustomerId",
                    proposal_row."PersonalOwnerId", proposal_row."CompanyId");
                  RETURN NEW;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "CT_PropostasMudancaAtendimento_IdentityProjection"
                  AFTER INSERT OR UPDATE ON "PropostasMudancaAtendimento"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_customer_proposal_identity_projection"();

                CREATE FUNCTION "validate_customer_identity_merge_review"(target_review_id uuid) RETURNS void
                LANGUAGE plpgsql AS $$
                DECLARE
                  review_row "RevisoesClientesSemelhantes"%ROWTYPE;
                  source_customer_id uuid;
                  survivor_member_id uuid;
                  expected_source_id uuid;
                  source_personal_owner_id uuid;
                  source_company_id uuid;
                  survivor_personal_owner_id uuid;
                  survivor_company_id uuid;
                  first_personal_owner_id uuid;
                  first_company_id uuid;
                  second_personal_owner_id uuid;
                  second_company_id uuid;
                BEGIN
                  SELECT * INTO review_row FROM "RevisoesClientesSemelhantes" WHERE "Id" = target_review_id;
                  IF NOT FOUND THEN RETURN; END IF;

                  SELECT "PersonalOwnerId", "CompanyId"
                    INTO first_personal_owner_id, first_company_id
                    FROM "ClientesContextuais" WHERE "Id" = review_row."FirstCustomerId";
                  IF NOT FOUND OR first_personal_owner_id IS DISTINCT FROM review_row."PersonalOwnerId" OR
                     first_company_id IS DISTINCT FROM review_row."CompanyId" THEN
                    RAISE EXCEPTION 'First customer crosses review context' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerDuplicateReview_Context';
                  END IF;

                  SELECT "PersonalOwnerId", "CompanyId"
                    INTO second_personal_owner_id, second_company_id
                    FROM "ClientesContextuais" WHERE "Id" = review_row."SecondCustomerId";
                  IF NOT FOUND OR second_personal_owner_id IS DISTINCT FROM review_row."PersonalOwnerId" OR
                     second_company_id IS DISTINCT FROM review_row."CompanyId" THEN
                    RAISE EXCEPTION 'Second customer crosses review context' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerDuplicateReview_Context';
                  END IF;

                  IF review_row."Status" <> 'Merged' THEN
                    IF EXISTS (SELECT 1 FROM "CustomerIdentityMergeMember" WHERE "ReviewId" = target_review_id) THEN
                      RAISE EXCEPTION 'Only merged reviews may have identity members' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Decision';
                    END IF;
                    RETURN;
                  END IF;

                  IF (SELECT count(*) FROM "CustomerIdentityMergeMember" WHERE "ReviewId" = target_review_id) <> 2 OR
                     (SELECT count(*) FROM "CustomerIdentityMergeMember" WHERE "ReviewId" = target_review_id AND "Role" = 'Source') <> 1 OR
                     (SELECT count(*) FROM "CustomerIdentityMergeMember" WHERE "ReviewId" = target_review_id AND "Role" = 'Survivor') <> 1 THEN
                    RAISE EXCEPTION 'Merged review must have exactly one source and one survivor member' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Pair';
                  END IF;

                  SELECT "CustomerId" INTO source_customer_id
                    FROM "CustomerIdentityMergeMember"
                   WHERE "ReviewId" = target_review_id AND "Role" = 'Source';
                  SELECT "CustomerId" INTO survivor_member_id
                    FROM "CustomerIdentityMergeMember"
                   WHERE "ReviewId" = target_review_id AND "Role" = 'Survivor';

                  IF survivor_member_id IS DISTINCT FROM review_row."SurvivorCustomerId" THEN
                    RAISE EXCEPTION 'Survivor member does not match the review decision' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Pair';
                  END IF;

                  expected_source_id := CASE
                    WHEN review_row."SurvivorCustomerId" = review_row."FirstCustomerId" THEN review_row."SecondCustomerId"
                    ELSE review_row."FirstCustomerId"
                  END;
                  IF source_customer_id IS DISTINCT FROM expected_source_id OR
                     survivor_member_id NOT IN (review_row."FirstCustomerId", review_row."SecondCustomerId") THEN
                    RAISE EXCEPTION 'Identity members do not match the reviewed pair' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Pair';
                  END IF;

                  SELECT "PersonalOwnerId", "CompanyId" INTO source_personal_owner_id, source_company_id
                    FROM "ClientesContextuais" WHERE "Id" = source_customer_id;
                  IF NOT FOUND OR source_personal_owner_id IS DISTINCT FROM review_row."PersonalOwnerId" OR
                     source_company_id IS DISTINCT FROM review_row."CompanyId" THEN
                    RAISE EXCEPTION 'Source identity member crosses customer review context' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Context';
                  END IF;

                  SELECT "PersonalOwnerId", "CompanyId" INTO survivor_personal_owner_id, survivor_company_id
                    FROM "ClientesContextuais" WHERE "Id" = survivor_member_id;
                  IF NOT FOUND OR survivor_personal_owner_id IS DISTINCT FROM review_row."PersonalOwnerId" OR
                     survivor_company_id IS DISTINCT FROM review_row."CompanyId" THEN
                    RAISE EXCEPTION 'Survivor identity member crosses customer review context' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentityMergeMember_Context';
                  END IF;
                END;
                $$;

                CREATE FUNCTION "validate_customer_identity_merge_review_trigger"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE review_id uuid;
                BEGIN
                  review_id := CASE WHEN TG_OP = 'DELETE' THEN OLD."Id" ELSE NEW."Id" END;
                  PERFORM "validate_customer_identity_merge_review"(review_id);
                  RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "CT_RevisoesClientesSemelhantes_IdentityMembers"
                  AFTER INSERT OR UPDATE OR DELETE ON "RevisoesClientesSemelhantes"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_customer_identity_merge_review_trigger"();

                CREATE FUNCTION "validate_customer_identity_merge_member_trigger"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                  old_review_id uuid;
                  new_review_id uuid;
                  source_customer_id uuid;
                BEGIN
                  IF TG_OP <> 'INSERT' THEN old_review_id := OLD."ReviewId"; END IF;
                  IF TG_OP <> 'DELETE' THEN new_review_id := NEW."ReviewId"; END IF;
                  IF old_review_id IS NOT NULL THEN
                    PERFORM "validate_customer_identity_merge_review"(old_review_id);
                  END IF;
                  IF new_review_id IS NOT NULL THEN
                    PERFORM "validate_customer_identity_merge_review"(new_review_id);
                  END IF;

                  IF TG_OP = 'DELETE' THEN RETURN NULL; END IF;
                  IF NEW."Role" = 'Source' THEN
                    source_customer_id := NEW."CustomerId";
                    IF EXISTS (
                         SELECT 1 FROM "AgendamentosContextuais" AS b
                          JOIN "RevisoesClientesSemelhantes" AS r ON r."Id" = NEW."ReviewId"
                          WHERE b."CustomerId" = source_customer_id AND
                            (b."IdentityCustomerId" IS DISTINCT FROM r."SurvivorCustomerId" OR
                             b."PersonalOwnerId" IS DISTINCT FROM r."PersonalOwnerId" OR
                             b."CompanyId" IS DISTINCT FROM r."CompanyId")) OR
                       EXISTS (
                         SELECT 1 FROM "PropostasMudancaAtendimento" AS p
                          JOIN "RevisoesClientesSemelhantes" AS r ON r."Id" = NEW."ReviewId"
                          WHERE p."CustomerId" = source_customer_id AND
                            (p."IdentityCustomerId" IS DISTINCT FROM r."SurvivorCustomerId" OR
                             p."PersonalOwnerId" IS DISTINCT FROM r."PersonalOwnerId" OR
                             p."CompanyId" IS DISTINCT FROM r."CompanyId")) THEN
                      RAISE EXCEPTION 'References to the source customer have not been projected to the selected survivor' USING ERRCODE = '23514', CONSTRAINT = 'CK_CustomerIdentity_Projection';
                    END IF;
                  END IF;
                  RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "CT_CustomerIdentityMergeMember_ReviewPair"
                  AFTER INSERT OR UPDATE OR DELETE ON "CustomerIdentityMergeMember"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_customer_identity_merge_member_trigger"();

                CREATE FUNCTION "set_customer_identity_projection_default"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NEW."IdentityCustomerId" IS NULL OR NEW."IdentityCustomerId" = '00000000-0000-0000-0000-000000000000'::uuid THEN
                    NEW."IdentityCustomerId" := NEW."CustomerId";
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_AgendamentosContextuais_IdentityProjectionDefault"
                  BEFORE INSERT ON "AgendamentosContextuais"
                  FOR EACH ROW EXECUTE FUNCTION "set_customer_identity_projection_default"();
                CREATE TRIGGER "TR_PropostasMudancaAtendimento_IdentityProjectionDefault"
                  BEFORE INSERT ON "PropostasMudancaAtendimento"
                  FOR EACH ROW EXECUTE FUNCTION "set_customer_identity_projection_default"();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM "RevisoesClientesSemelhantes" WHERE "Status" = 'Merged') OR
                     EXISTS (SELECT 1 FROM "CustomerIdentityMergeMember") THEN
                    RAISE EXCEPTION 'Cannot roll back persisted customer identity merges; use a forward repair or a validated restore';
                  END IF;
                END;
                $$;
                """);

            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_AgendamentosContextuais_IdentityProjectionDefault" ON "AgendamentosContextuais";
                DROP TRIGGER IF EXISTS "TR_PropostasMudancaAtendimento_IdentityProjectionDefault" ON "PropostasMudancaAtendimento";
                DROP TRIGGER IF EXISTS "CT_AgendamentosContextuais_IdentityProjection" ON "AgendamentosContextuais";
                DROP TRIGGER IF EXISTS "CT_PropostasMudancaAtendimento_IdentityProjection" ON "PropostasMudancaAtendimento";
                DROP TRIGGER IF EXISTS "CT_CustomerIdentityMergeMember_ReviewPair" ON "CustomerIdentityMergeMember";
                DROP TRIGGER IF EXISTS "CT_RevisoesClientesSemelhantes_IdentityMembers" ON "RevisoesClientesSemelhantes";
                DROP TRIGGER IF EXISTS "TR_CustomerIdentity_ContextImmutable" ON "ClientesContextuais";
                DROP TRIGGER IF EXISTS "TR_AgendamentosContextuais_HistoricalCustomer" ON "AgendamentosContextuais";
                DROP TRIGGER IF EXISTS "TR_PropostasMudancaAtendimento_HistoricalCustomer" ON "PropostasMudancaAtendimento";
                DROP TRIGGER IF EXISTS "TR_CustomerIdentityMergeMember_Immutable" ON "CustomerIdentityMergeMember";
                DROP TRIGGER IF EXISTS "TR_CustomerDuplicateReview_Immutable" ON "RevisoesClientesSemelhantes";

                DROP FUNCTION IF EXISTS "set_customer_identity_projection_default"();
                DROP FUNCTION IF EXISTS "validate_customer_identity_merge_member_trigger"();
                DROP FUNCTION IF EXISTS "validate_customer_identity_merge_review_trigger"();
                DROP FUNCTION IF EXISTS "validate_customer_identity_merge_review"(uuid);
                DROP FUNCTION IF EXISTS "validate_customer_proposal_identity_projection"();
                DROP FUNCTION IF EXISTS "validate_customer_booking_identity_projection"();
                DROP FUNCTION IF EXISTS "validate_customer_identity_projection"(uuid, uuid, uuid, uuid);
                DROP FUNCTION IF EXISTS "resolve_customer_identity"(uuid);
                DROP FUNCTION IF EXISTS "guard_customer_identity_context_change"();
                DROP FUNCTION IF EXISTS "guard_historical_customer_reference"();
                DROP FUNCTION IF EXISTS "guard_customer_identity_merge_member"();
                DROP FUNCTION IF EXISTS "guard_customer_duplicate_review"();

                ALTER TABLE "AgendamentosContextuais" DROP CONSTRAINT "excl_v2_cliente_empresa";
                ALTER TABLE "PropostasMudancaAtendimento" DROP CONSTRAINT "excl_proposta_cliente_empresa";
                ALTER TABLE "AgendamentosContextuais"
                  ADD CONSTRAINT "excl_v2_cliente_empresa"
                  EXCLUDE USING gist ("CompanyId" WITH =, "CustomerId" WITH =, "TimeRange" WITH &&)
                  WHERE ("CompanyId" IS NOT NULL AND "Status" <> 'Cancelado' AND "AllowCustomerOverlap" = false);
                ALTER TABLE "PropostasMudancaAtendimento"
                  ADD CONSTRAINT "excl_proposta_cliente_empresa"
                  EXCLUDE USING gist ("CompanyId" WITH =, "CustomerId" WITH =, "TimeRange" WITH &&)
                  WHERE ("CompanyId" IS NOT NULL AND "Status" = 'Pending');
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_AgendamentosContextuais_ClientesContextuais_IdentityCustomerId",
                table: "AgendamentosContextuais");

            migrationBuilder.DropForeignKey(
                name: "FK_PropostasMudancaAtendimento_ClientesContextuais_IdentityCustomerId",
                table: "PropostasMudancaAtendimento");

            migrationBuilder.DropIndex(
                name: "IX_AgendamentosContextuais_IdentityCustomerId",
                table: "AgendamentosContextuais");

            migrationBuilder.DropIndex(
                name: "IX_PropostasMudancaAtendimento_IdentityCustomerId",
                table: "PropostasMudancaAtendimento");

            migrationBuilder.DropTable(name: "CustomerIdentityMergeMember");

            migrationBuilder.DropColumn(name: "IdentityCustomerId", table: "AgendamentosContextuais");
            migrationBuilder.DropColumn(name: "IdentityCustomerId", table: "PropostasMudancaAtendimento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RevisaoClientes_UnificacaoEscolhas",
                table: "RevisoesClientesSemelhantes");
            migrationBuilder.DropCheckConstraint(
                name: "CK_RevisaoClientes_Decisao",
                table: "RevisoesClientesSemelhantes");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RevisaoClientes_Decisao",
                table: "RevisoesClientesSemelhantes",
                sql: "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL) OR (\"Status\" = 'Different' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" >= \"CreatedAtUtc\")");

            migrationBuilder.DropColumn(name: "SurvivorCustomerId", table: "RevisoesClientesSemelhantes");
            migrationBuilder.DropColumn(name: "NameSourceCustomerId", table: "RevisoesClientesSemelhantes");
            migrationBuilder.DropColumn(name: "EmailSourceCustomerId", table: "RevisoesClientesSemelhantes");
            migrationBuilder.DropColumn(name: "MobileSourceCustomerId", table: "RevisoesClientesSemelhantes");
            migrationBuilder.DropColumn(name: "ActiveSourceCustomerId", table: "RevisoesClientesSemelhantes");
        }
    }
}
