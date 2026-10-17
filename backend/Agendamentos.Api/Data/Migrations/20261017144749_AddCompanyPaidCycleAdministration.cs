using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyPaidCycleAdministration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SubscriptionPaidCycles_Origin_EvidenceReference",
                table: "SubscriptionPaidCycles");

            migrationBuilder.AddColumn<Guid>(
                name: "AnnulmentId",
                table: "SubscriptionPaidCycles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CompanyPaidCycleAnnulments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CycleId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PayloadHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AnnulledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyPaidCycleAnnulments", x => x.Id);
                    table.CheckConstraint("CK_PaidCycleAnnulment_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_PaidCycleAnnulment_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000' AND \"CompanyId\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_PaidCycleAnnulment_Reason", "\"Reason\" = btrim(\"Reason\") AND length(\"Reason\") BETWEEN 10 AND 500 AND \"Reason\" !~ '[[:cntrl:]]'");
                    table.ForeignKey(
                        name: "FK_CompanyPaidCycleAnnulments_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyPaidCycleAnnulments_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyPaidCycleAnnulments_SubscriptionPaidCycles_CycleId",
                        column: x => x.CycleId,
                        principalTable: "SubscriptionPaidCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyPaidCycleCommands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CycleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PayloadHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyPaidCycleCommands", x => x.Id);
                    table.CheckConstraint("CK_PaidCycleCommand_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_PaidCycleCommand_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000' AND \"CompanyId\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_CompanyPaidCycleCommands_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyPaidCycleCommands_Empresas_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyPaidCycleCommands_SubscriptionPaidCycles_CycleId",
                        column: x => x.CycleId,
                        principalTable: "SubscriptionPaidCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaidCycles_Origin_EvidenceReference",
                table: "SubscriptionPaidCycles",
                columns: new[] { "Origin", "EvidenceReference" },
                unique: true,
                filter: "\"AnnulmentId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyPaidCycleAnnulments_ActorId_CommandId",
                table: "CompanyPaidCycleAnnulments",
                columns: new[] { "ActorId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyPaidCycleAnnulments_CompanyId",
                table: "CompanyPaidCycleAnnulments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyPaidCycleAnnulments_CycleId",
                table: "CompanyPaidCycleAnnulments",
                column: "CycleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyPaidCycleCommands_ActorId_CommandId",
                table: "CompanyPaidCycleCommands",
                columns: new[] { "ActorId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyPaidCycleCommands_CompanyId",
                table: "CompanyPaidCycleCommands",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyPaidCycleCommands_CycleId",
                table: "CompanyPaidCycleCommands",
                column: "CycleId",
                unique: true);

            migrationBuilder.Sql("""
                ALTER TABLE "SubscriptionPaidCycles" DROP CONSTRAINT "excl_paid_cycle_company";
                ALTER TABLE "SubscriptionPaidCycles"
                ADD CONSTRAINT "excl_paid_cycle_company"
                EXCLUDE USING gist ("CompanyId" WITH =, tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&)
                WHERE ("CompanyId" IS NOT NULL AND "AnnulmentId" IS NULL);

                CREATE FUNCTION "reject_annulled_paid_cycle_insert"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NEW."AnnulmentId" IS NOT NULL THEN
                    RAISE EXCEPTION 'Paid cycles cannot be created annulled' USING ERRCODE = '23514', CONSTRAINT = 'TR_SubscriptionPaidCycle_InsertUnannulled';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_SubscriptionPaidCycle_InsertUnannulled"
                  BEFORE INSERT ON "SubscriptionPaidCycles"
                  FOR EACH ROW EXECUTE FUNCTION "reject_annulled_paid_cycle_insert"();

                CREATE FUNCTION "guard_subscription_paid_cycle_mutation"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF TG_OP = 'UPDATE'
                    AND NEW."Id" IS NOT DISTINCT FROM OLD."Id"
                    AND NEW."PersonalOwnerId" IS NOT DISTINCT FROM OLD."PersonalOwnerId"
                    AND NEW."CompanyId" IS NOT DISTINCT FROM OLD."CompanyId"
                    AND NEW."SpaceLimit" IS NOT DISTINCT FROM OLD."SpaceLimit"
                    AND NEW."StartsAtUtc" IS NOT DISTINCT FROM OLD."StartsAtUtc"
                    AND NEW."EndsAtUtc" IS NOT DISTINCT FROM OLD."EndsAtUtc"
                    AND NEW."RecordedAtUtc" IS NOT DISTINCT FROM OLD."RecordedAtUtc"
                    AND NEW."Origin" IS NOT DISTINCT FROM OLD."Origin"
                    AND NEW."EvidenceReference" IS NOT DISTINCT FROM OLD."EvidenceReference"
                    AND OLD."AnnulmentId" IS NULL
                    AND NEW."AnnulmentId" IS NOT NULL
                    AND OLD."CompanyId" IS NOT NULL
                    AND OLD."PersonalOwnerId" IS NULL
                    AND OLD."Origin" = 'ApprovedPayment'
                    AND EXISTS (
                      SELECT 1 FROM "CompanyPaidCycleAnnulments" annulment
                      WHERE annulment."Id" = NEW."AnnulmentId"
                        AND annulment."CycleId" = OLD."Id"
                        AND annulment."CompanyId" = OLD."CompanyId")
                  THEN
                    RETURN NEW;
                  END IF;
                  RAISE EXCEPTION 'Paid cycles are immutable except for one proven annulment mark' USING ERRCODE = '23514', CONSTRAINT = 'TR_SubscriptionPaidCycle_Immutable';
                END;
                $$;

                CREATE TRIGGER "TR_SubscriptionPaidCycle_Immutable"
                  BEFORE UPDATE OR DELETE ON "SubscriptionPaidCycles"
                  FOR EACH ROW EXECUTE FUNCTION "guard_subscription_paid_cycle_mutation"();

                CREATE FUNCTION "validate_paid_cycle_annulment_proof"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                  cycle_row "SubscriptionPaidCycles"%ROWTYPE;
                BEGIN
                  SELECT * INTO cycle_row FROM "SubscriptionPaidCycles" WHERE "Id" = NEW."Id";
                  IF NOT FOUND OR cycle_row."AnnulmentId" IS NULL THEN RETURN NULL; END IF;
                  IF cycle_row."CompanyId" IS NULL
                    OR cycle_row."PersonalOwnerId" IS NOT NULL
                    OR cycle_row."Origin" <> 'ApprovedPayment'
                    OR NOT EXISTS (
                      SELECT 1 FROM "CompanyPaidCycleAnnulments" annulment
                      WHERE annulment."Id" = cycle_row."AnnulmentId"
                        AND annulment."CycleId" = cycle_row."Id"
                        AND annulment."CompanyId" = cycle_row."CompanyId")
                  THEN
                    RAISE EXCEPTION 'Annulled paid cycle is not backed by its annulment' USING ERRCODE = '23514', CONSTRAINT = 'TR_SubscriptionPaidCycle_AnnulmentProof';
                  END IF;
                  RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "TR_SubscriptionPaidCycle_AnnulmentProof"
                  AFTER INSERT OR UPDATE ON "SubscriptionPaidCycles"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_paid_cycle_annulment_proof"();

                CREATE FUNCTION "validate_paid_cycle_command_insert"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NOT EXISTS (
                    SELECT 1 FROM "SubscriptionPaidCycles" cycle
                    WHERE cycle."Id" = NEW."CycleId"
                      AND cycle."CompanyId" = NEW."CompanyId"
                      AND cycle."PersonalOwnerId" IS NULL
                      AND cycle."Origin" = 'ApprovedPayment'
                      AND cycle."RecordedAtUtc" = NEW."RecordedAtUtc")
                  THEN
                    RAISE EXCEPTION 'Paid cycle command does not match its cycle' USING ERRCODE = '23514', CONSTRAINT = 'TR_PaidCycleCommand_Coherent';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_PaidCycleCommand_Coherent"
                  BEFORE INSERT ON "CompanyPaidCycleCommands"
                  FOR EACH ROW EXECUTE FUNCTION "validate_paid_cycle_command_insert"();

                CREATE FUNCTION "validate_paid_cycle_annulment_insert"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NOT EXISTS (
                    SELECT 1 FROM "SubscriptionPaidCycles" cycle
                    WHERE cycle."Id" = NEW."CycleId"
                      AND cycle."CompanyId" = NEW."CompanyId"
                      AND cycle."PersonalOwnerId" IS NULL
                      AND cycle."Origin" = 'ApprovedPayment'
                      AND cycle."AnnulmentId" IS NULL
                      AND cycle."RecordedAtUtc" <= NEW."AnnulledAtUtc")
                  THEN
                    RAISE EXCEPTION 'Paid cycle annulment does not match an annullable cycle' USING ERRCODE = '23514', CONSTRAINT = 'TR_PaidCycleAnnulment_Coherent';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_PaidCycleAnnulment_Coherent"
                  BEFORE INSERT ON "CompanyPaidCycleAnnulments"
                  FOR EACH ROW EXECUTE FUNCTION "validate_paid_cycle_annulment_insert"();

                CREATE FUNCTION "validate_paid_cycle_annulment_applied"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NOT EXISTS (
                    SELECT 1 FROM "SubscriptionPaidCycles" cycle
                    WHERE cycle."Id" = NEW."CycleId" AND cycle."AnnulmentId" = NEW."Id")
                  THEN
                    RAISE EXCEPTION 'Paid cycle annulment was not applied to its cycle' USING ERRCODE = '23514', CONSTRAINT = 'TR_PaidCycleAnnulment_Applied';
                  END IF;
                  RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER "TR_PaidCycleAnnulment_Applied"
                  AFTER INSERT ON "CompanyPaidCycleAnnulments"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_paid_cycle_annulment_applied"();

                CREATE FUNCTION "reject_paid_cycle_fact_mutation"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  RAISE EXCEPTION 'Paid cycle facts are append-only' USING ERRCODE = '23514', CONSTRAINT = TG_NAME;
                END;
                $$;

                CREATE TRIGGER "TR_CompanyPaidCycleCommand_Immutable"
                  BEFORE UPDATE OR DELETE ON "CompanyPaidCycleCommands"
                  FOR EACH ROW EXECUTE FUNCTION "reject_paid_cycle_fact_mutation"();

                CREATE TRIGGER "TR_CompanyPaidCycleAnnulment_Immutable"
                  BEFORE UPDATE OR DELETE ON "CompanyPaidCycleAnnulments"
                  FOR EACH ROW EXECUTE FUNCTION "reject_paid_cycle_fact_mutation"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão removeria a proteção dos ciclos pagos, comandos e anulações. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
