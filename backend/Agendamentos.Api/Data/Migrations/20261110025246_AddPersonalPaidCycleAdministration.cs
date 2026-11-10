using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalPaidCycleAdministration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PersonalPaidCycleAnnulments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CycleId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PayloadHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AnnulledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalPaidCycleAnnulments", x => x.Id);
                    table.CheckConstraint("CK_PersonalPaidCycleAnnulment_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_PersonalPaidCycleAnnulment_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000' AND \"UserId\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_PersonalPaidCycleAnnulment_Reason", "\"Reason\" = btrim(\"Reason\") AND length(\"Reason\") BETWEEN 10 AND 500 AND \"Reason\" !~ '[[:cntrl:]]'");
                    table.ForeignKey(
                        name: "FK_PersonalPaidCycleAnnulments_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalPaidCycleAnnulments_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalPaidCycleAnnulments_SubscriptionPaidCycles_CycleId",
                        column: x => x.CycleId,
                        principalTable: "SubscriptionPaidCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonalPaidCycleCommands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CycleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PayloadHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalPaidCycleCommands", x => x.Id);
                    table.CheckConstraint("CK_PersonalPaidCycleCommand_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_PersonalPaidCycleCommand_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000' AND \"UserId\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_PersonalPaidCycleCommands_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalPaidCycleCommands_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalPaidCycleCommands_SubscriptionPaidCycles_CycleId",
                        column: x => x.CycleId,
                        principalTable: "SubscriptionPaidCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalPaidCycleAnnulments_ActorId_CommandId",
                table: "PersonalPaidCycleAnnulments",
                columns: new[] { "ActorId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalPaidCycleAnnulments_CycleId",
                table: "PersonalPaidCycleAnnulments",
                column: "CycleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalPaidCycleAnnulments_UserId",
                table: "PersonalPaidCycleAnnulments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalPaidCycleCommands_ActorId_CommandId",
                table: "PersonalPaidCycleCommands",
                columns: new[] { "ActorId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalPaidCycleCommands_CycleId",
                table: "PersonalPaidCycleCommands",
                column: "CycleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalPaidCycleCommands_UserId",
                table: "PersonalPaidCycleCommands",
                column: "UserId");

            migrationBuilder.Sql("""
                ALTER TABLE "SubscriptionPaidCycles" DROP CONSTRAINT "excl_paid_cycle_personal";
                ALTER TABLE "SubscriptionPaidCycles"
                ADD CONSTRAINT "excl_paid_cycle_personal"
                EXCLUDE USING gist ("PersonalOwnerId" WITH =, tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&)
                WHERE ("PersonalOwnerId" IS NOT NULL AND "AnnulmentId" IS NULL);

                CREATE OR REPLACE FUNCTION "guard_subscription_paid_cycle_mutation"() RETURNS trigger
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
                    AND OLD."Origin" = 'ApprovedPayment'
                    AND (
                      (OLD."CompanyId" IS NOT NULL AND OLD."PersonalOwnerId" IS NULL AND EXISTS (
                        SELECT 1 FROM "CompanyPaidCycleAnnulments" annulment
                        WHERE annulment."Id" = NEW."AnnulmentId"
                          AND annulment."CycleId" = OLD."Id"
                          AND annulment."CompanyId" = OLD."CompanyId"))
                      OR
                      (OLD."PersonalOwnerId" IS NOT NULL AND OLD."CompanyId" IS NULL AND EXISTS (
                        SELECT 1 FROM "PersonalPaidCycleAnnulments" annulment
                        WHERE annulment."Id" = NEW."AnnulmentId"
                          AND annulment."CycleId" = OLD."Id"
                          AND annulment."UserId" = OLD."PersonalOwnerId")))
                  THEN
                    RETURN NEW;
                  END IF;
                  RAISE EXCEPTION 'Paid cycles are immutable except for one proven annulment mark' USING ERRCODE = '23514', CONSTRAINT = 'TR_SubscriptionPaidCycle_Immutable';
                END;
                $$;

                CREATE OR REPLACE FUNCTION "validate_paid_cycle_annulment_proof"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                  cycle_row "SubscriptionPaidCycles"%ROWTYPE;
                BEGIN
                  SELECT * INTO cycle_row FROM "SubscriptionPaidCycles" WHERE "Id" = NEW."Id";
                  IF NOT FOUND OR cycle_row."AnnulmentId" IS NULL THEN RETURN NULL; END IF;
                  IF cycle_row."Origin" <> 'ApprovedPayment'
                    OR NOT (
                      (cycle_row."CompanyId" IS NOT NULL AND cycle_row."PersonalOwnerId" IS NULL AND EXISTS (
                        SELECT 1 FROM "CompanyPaidCycleAnnulments" annulment
                        WHERE annulment."Id" = cycle_row."AnnulmentId"
                          AND annulment."CycleId" = cycle_row."Id"
                          AND annulment."CompanyId" = cycle_row."CompanyId"))
                      OR
                      (cycle_row."PersonalOwnerId" IS NOT NULL AND cycle_row."CompanyId" IS NULL AND EXISTS (
                        SELECT 1 FROM "PersonalPaidCycleAnnulments" annulment
                        WHERE annulment."Id" = cycle_row."AnnulmentId"
                          AND annulment."CycleId" = cycle_row."Id"
                          AND annulment."UserId" = cycle_row."PersonalOwnerId")))
                  THEN
                    RAISE EXCEPTION 'Annulled paid cycle is not backed by its annulment' USING ERRCODE = '23514', CONSTRAINT = 'TR_SubscriptionPaidCycle_AnnulmentProof';
                  END IF;
                  RETURN NULL;
                END;
                $$;

                CREATE FUNCTION "validate_personal_paid_cycle_command_insert"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NOT EXISTS (
                    SELECT 1 FROM "SubscriptionPaidCycles" cycle
                    WHERE cycle."Id" = NEW."CycleId"
                      AND cycle."PersonalOwnerId" = NEW."UserId"
                      AND cycle."CompanyId" IS NULL
                      AND cycle."Origin" = 'ApprovedPayment'
                      AND cycle."RecordedAtUtc" = NEW."RecordedAtUtc")
                  THEN
                    RAISE EXCEPTION 'Personal paid cycle command does not match its cycle' USING ERRCODE = '23514', CONSTRAINT = 'TR_PersonalPaidCycleCommand_Coherent';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_PersonalPaidCycleCommand_Coherent"
                  BEFORE INSERT ON "PersonalPaidCycleCommands"
                  FOR EACH ROW EXECUTE FUNCTION "validate_personal_paid_cycle_command_insert"();

                CREATE FUNCTION "validate_personal_paid_cycle_annulment_insert"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                  IF NOT EXISTS (
                    SELECT 1 FROM "SubscriptionPaidCycles" cycle
                    WHERE cycle."Id" = NEW."CycleId"
                      AND cycle."PersonalOwnerId" = NEW."UserId"
                      AND cycle."CompanyId" IS NULL
                      AND cycle."Origin" = 'ApprovedPayment'
                      AND cycle."AnnulmentId" IS NULL
                      AND cycle."RecordedAtUtc" <= NEW."AnnulledAtUtc")
                  THEN
                    RAISE EXCEPTION 'Personal paid cycle annulment does not match an annullable cycle' USING ERRCODE = '23514', CONSTRAINT = 'TR_PersonalPaidCycleAnnulment_Coherent';
                  END IF;
                  RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_PersonalPaidCycleAnnulment_Coherent"
                  BEFORE INSERT ON "PersonalPaidCycleAnnulments"
                  FOR EACH ROW EXECUTE FUNCTION "validate_personal_paid_cycle_annulment_insert"();

                CREATE CONSTRAINT TRIGGER "TR_PersonalPaidCycleAnnulment_Applied"
                  AFTER INSERT ON "PersonalPaidCycleAnnulments"
                  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION "validate_paid_cycle_annulment_applied"();

                CREATE TRIGGER "TR_PersonalPaidCycleCommand_Immutable"
                  BEFORE UPDATE OR DELETE ON "PersonalPaidCycleCommands"
                  FOR EACH ROW EXECUTE FUNCTION "reject_paid_cycle_fact_mutation"();

                CREATE TRIGGER "TR_PersonalPaidCycleAnnulment_Immutable"
                  BEFORE UPDATE OR DELETE ON "PersonalPaidCycleAnnulments"
                  FOR EACH ROW EXECUTE FUNCTION "reject_paid_cycle_fact_mutation"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("A reversão removeria comandos, anulações e a proteção dos ciclos pagos pessoais. Use uma correção progressiva ou restauração previamente aprovada.");
        }
    }
}
