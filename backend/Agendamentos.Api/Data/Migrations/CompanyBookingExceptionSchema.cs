namespace Agendamentos.Api.Data.Migrations;

internal static class CompanyBookingExceptionSchema
{
    internal const string Up = """
        CREATE FUNCTION "guard_m2_proposal_write"() RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE owner_id uuid;
        BEGIN
          IF TG_OP = 'DELETE' THEN
            RAISE EXCEPTION 'M2 proposals preserve their history' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Immutable';
          END IF;
          IF TG_OP = 'INSERT' THEN
            SELECT "ProprietarioId" INTO owner_id FROM "Empresas" WHERE "Id" = NEW."CompanyId" FOR SHARE;
            IF NEW."Status" <> 'AwaitingBoth' OR NEW."OwnerIdAtCreation" IS DISTINCT FROM owner_id
              OR NEW."IdentityCustomerId" <> NEW."CustomerId"
              OR "resolve_customer_identity"(NEW."CustomerId") <> NEW."CustomerId"
              OR NOT EXISTS (SELECT 1 FROM "VinculosEmpresa" m JOIN "AspNetUsers" u ON u."Id" = m."UsuarioId"
                JOIN "ConvitesEmpresa" i ON i."Id" = m."AcceptedInvitationId"
                WHERE m."Id" = NEW."MembershipId" AND m."EmpresaId" = NEW."CompanyId"
                  AND m."UsuarioId" = NEW."ProfessionalId" AND m."Papel" = 'Profissional' AND m."Estado" = 'Ativo'
                  AND u."AccessEnabled" AND NOT u."PendingInvitation" AND i."Id" = NEW."CurrentInvitationId"
                  AND i."Status" = 'Accepted') THEN
              RAISE EXCEPTION 'Invalid M2 creation context' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Creation';
            END IF;
            RETURN NEW;
          END IF;
          IF (to_jsonb(NEW) - ARRAY['Status','ProfessionalAcceptedAtUtc','OwnerAcceptedAtUtc','TerminalAtUtc',
              'TerminalCausalAtUtc','TerminalReason','BookingId','IdentityCustomerId']) IS DISTINCT FROM
             (to_jsonb(OLD) - ARRAY['Status','ProfessionalAcceptedAtUtc','OwnerAcceptedAtUtc','TerminalAtUtc',
              'TerminalCausalAtUtc','TerminalReason','BookingId','IdentityCustomerId']) THEN
            RAISE EXCEPTION 'M2 consent facts are immutable' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Immutable';
          END IF;
          IF OLD."Status" NOT IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner') OR NEW."Status" = OLD."Status" THEN
            IF (to_jsonb(NEW) - 'IdentityCustomerId') IS DISTINCT FROM (to_jsonb(OLD) - 'IdentityCustomerId') THEN
              RAISE EXCEPTION 'M2 terminal history is immutable' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Immutable';
            END IF;
          ELSIF NEW."IdentityCustomerId" <> OLD."IdentityCustomerId"
            OR NOT ((OLD."Status" = 'AwaitingBoth' AND NEW."Status" IN ('AwaitingProfessional','AwaitingOwner','Declined','Withdrawn','Expired','Invalidated'))
              OR (OLD."Status" IN ('AwaitingProfessional','AwaitingOwner') AND NEW."Status" IN ('Effective','Declined','Withdrawn','Expired','Invalidated'))) THEN
            RAISE EXCEPTION 'Invalid M2 transition' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Transition';
          END IF;
          RETURN NEW;
        END; $$;
        CREATE TRIGGER "TR_M2_ProposalWrite" BEFORE INSERT OR UPDATE OR DELETE ON "PropostasExcecaoAgenda"
          FOR EACH ROW EXECUTE FUNCTION "guard_m2_proposal_write"();

        CREATE FUNCTION "guard_m2_decision_write"() RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE p "PropostasExcecaoAgenda"%ROWTYPE; owner_id uuid; professional boolean; owner_part boolean;
          identity_review_id uuid;
        BEGIN
          IF TG_OP <> 'INSERT' THEN
            RAISE EXCEPTION 'M2 decisions are append only' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Immutable';
          END IF;
          SELECT * INTO p FROM "PropostasExcecaoAgenda" WHERE "Id" = NEW."ProposalId";
          IF NOT FOUND OR NEW."FactsDigest" IS DISTINCT FROM p."FactsDigest" THEN
            RAISE EXCEPTION 'M2 decision facts differ' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_DecisionFacts';
          END IF;
          IF NEW."Kind" = 'Expire' THEN RETURN NEW; END IF;
          IF NOT EXISTS (SELECT 1 FROM "AspNetUsers" WHERE "Id" = NEW."ActorId" AND "AccessEnabled" AND NOT "PendingInvitation") THEN
            RAISE EXCEPTION 'M2 actor is unavailable' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Authority';
          END IF;
          SELECT "ProprietarioId" INTO owner_id FROM "Empresas" WHERE "Id" = p."CompanyId" FOR SHARE;
          owner_part := NEW."ActorId" = owner_id;
          professional := NEW."ActorId" = p."ProfessionalId" AND EXISTS (SELECT 1 FROM "VinculosEmpresa" m
            WHERE m."EmpresaId" = p."CompanyId" AND m."UsuarioId" = p."ProfessionalId"
              AND m."Papel" = 'Profissional' AND m."Estado" = 'Ativo');
          IF NEW."ActedAsOwner" IS DISTINCT FROM owner_part OR NEW."ActedAsProfessional" IS DISTINCT FROM professional
            OR NEW."ObservedOwnerId" IS DISTINCT FROM owner_id THEN
            RAISE EXCEPTION 'M2 observed authority differs' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Authority';
          END IF;
          IF NEW."Kind" = 'Create' THEN
            IF NEW."ActorId" <> p."CreatedById" OR NOT (owner_part OR professional OR EXISTS (
              SELECT 1 FROM "PermissoesVinculo" g JOIN "VinculosEmpresa" m ON m."Id" = g."VinculoId"
              WHERE m."EmpresaId" = p."CompanyId" AND m."UsuarioId" = NEW."ActorId" AND m."Estado" = 'Ativo'
                AND g."Funcao" = 'AgendaGerir' AND g."Permitida") OR EXISTS (
              SELECT 1 FROM "VinculosEmpresa" m WHERE m."EmpresaId" = p."CompanyId"
                AND m."UsuarioId" = NEW."ActorId" AND m."Estado" = 'Ativo' AND m."Papel" = 'Atendente'
                AND NOT EXISTS (SELECT 1 FROM "PermissoesVinculo" g WHERE g."VinculoId" = m."Id"
                  AND g."Funcao" = 'AgendaGerir' AND NOT g."Permitida"))) THEN
              RAISE EXCEPTION 'M2 creator is not authorized' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Authority';
            END IF;
            SELECT "ReviewId" INTO identity_review_id FROM "CustomerIdentityMergeMember" WHERE "CustomerId" = p."CustomerId";
            IF NEW."ObservedIdentityReviewId" IS DISTINCT FROM identity_review_id THEN
              RAISE EXCEPTION 'M2 identity witness differs' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_IdentityWitness';
            END IF;
          ELSIF NOT (owner_part OR professional) THEN
            RAISE EXCEPTION 'M2 action needs a current party' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Authority';
          END IF;
          IF NEW."Kind" IN ('AcceptProfessional','AcceptCompany','Decline','Withdraw','Effectivate')
            AND (owner_id <> p."OwnerIdAtCreation" OR NOT EXISTS (SELECT 1 FROM "VinculosEmpresa" m
              JOIN "AspNetUsers" u ON u."Id" = m."UsuarioId" JOIN "ConvitesEmpresa" i ON i."Id" = m."AcceptedInvitationId"
              WHERE m."Id" = p."MembershipId" AND m."EmpresaId" = p."CompanyId" AND m."UsuarioId" = p."ProfessionalId"
                AND m."Estado" = 'Ativo' AND m."Papel" = 'Profissional' AND u."AccessEnabled" AND NOT u."PendingInvitation"
                AND i."Id" = p."CurrentInvitationId" AND i."Status" = 'Accepted')) THEN
            RAISE EXCEPTION 'M2 consent context changed' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Authority';
          END IF;
          IF NEW."Kind" IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw','Effectivate') AND
            (NEW."ObservedMembershipId" IS DISTINCT FROM p."MembershipId"
              OR NEW."ObservedCurrentInvitationId" IS DISTINCT FROM p."CurrentInvitationId"
              OR NEW."ObservedRootInvitationId" IS DISTINCT FROM p."RootInvitationId") THEN
            RAISE EXCEPTION 'M2 observed agreement differs' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Authority';
          END IF;
          RETURN NEW;
        END; $$;
        CREATE TRIGGER "TR_M2_DecisionWrite" BEFORE INSERT OR UPDATE OR DELETE ON "DecisoesExcecaoAgenda"
          FOR EACH ROW EXECUTE FUNCTION "guard_m2_decision_write"();

        CREATE FUNCTION "validate_m2_proposal"(target_id uuid, check_origin boolean) RETURNS void LANGUAGE plpgsql AS $$
        DECLARE p "PropostasExcecaoAgenda"%ROWTYPE; d "DecisoesExcecaoAgenda"%ROWTYPE;
          b "AgendamentosContextuais"%ROWTYPE; terminal_count integer; expected_pending text; terminal_kind text;
        BEGIN
          SELECT * INTO p FROM "PropostasExcecaoAgenda" WHERE "Id" = target_id;
          IF NOT FOUND THEN RETURN; END IF;
          PERFORM "validate_customer_identity_projection"(p."CustomerId", p."IdentityCustomerId", NULL, p."CompanyId");
          IF NOT EXISTS (SELECT 1 FROM "EspacosEmpresa" WHERE "Id" = p."SpaceId" AND "EmpresaId" = p."CompanyId")
            OR NOT EXISTS (SELECT 1 FROM "ServicosContextuais" WHERE "Id" = p."ServiceId" AND "CompanyId" = p."CompanyId" AND "PersonalOwnerId" IS NULL)
            OR NOT EXISTS (SELECT 1 FROM "VinculosEmpresa" WHERE "Id" = p."MembershipId" AND "EmpresaId" = p."CompanyId" AND "UsuarioId" = p."ProfessionalId")
            OR NOT EXISTS (
              WITH RECURSIVE chain AS (
                SELECT i.*, ARRAY[i."Id"] AS path FROM "ConvitesEmpresa" i WHERE i."Id" = p."CurrentInvitationId"
                UNION ALL SELECT i.*, c.path || i."Id" FROM chain c JOIN "ConvitesEmpresa" i ON i."Id" = c."ReplacesInvitationId"
                  WHERE NOT i."Id" = ANY(c.path))
              SELECT 1 FROM chain WHERE "Id" = p."RootInvitationId" AND "ReplacesInvitationId" IS NULL
                AND NOT EXISTS (SELECT 1 FROM chain WHERE "CompanyId" <> p."CompanyId" OR "InviteeId" <> p."ProfessionalId"
                  OR "Role" <> 'Profissional' OR "Status" NOT IN ('Accepted','Superseded'))) THEN
            RAISE EXCEPTION 'M2 snapshot crosses its context' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Context';
          END IF;
          IF EXISTS (SELECT 1 FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id" AND
            ("FactsDigest" <> p."FactsDigest" OR "CausalAtUtc" < p."CreatedAtUtc"
              OR ("Kind" <> 'Expire' AND "CausalAtUtc" >= p."StartsAtUtc"))) THEN
            RAISE EXCEPTION 'M2 decision does not prove its facts' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_DecisionFacts';
          END IF;
          SELECT * INTO d FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id" AND "Kind" = 'Create';
          IF NOT FOUND OR d."ActorId" IS DISTINCT FROM p."CreatedById" OR d."CausalAtUtc" <> p."CreatedAtUtc"
            OR d."RecordedAtUtc" <> p."CreatedAtUtc" OR d."FromStatus" <> 'AwaitingBoth' OR d."ToStatus" <> 'AwaitingBoth'
            OR d."ObservedOwnerId" IS DISTINCT FROM p."OwnerIdAtCreation"
            OR d."ObservedMembershipId" IS DISTINCT FROM p."MembershipId"
            OR d."ObservedCurrentInvitationId" IS DISTINCT FROM p."CurrentInvitationId"
            OR d."ObservedRootInvitationId" IS DISTINCT FROM p."RootInvitationId"
            OR (d."ObservedIdentityReviewId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "RevisoesClientesSemelhantes" r
              WHERE r."Id" = d."ObservedIdentityReviewId" AND r."Status" = 'Merged' AND r."CompanyId" = p."CompanyId"
                AND r."PersonalOwnerId" IS NULL AND r."SurvivorCustomerId" = p."CustomerId")) THEN
            RAISE EXCEPTION 'M2 creation proof is missing or inconsistent' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_CreationProof';
          END IF;
          IF (SELECT count(*) FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id" AND "Kind" = 'AcceptProfessional')
              <> (CASE WHEN p."ProfessionalAcceptedAtUtc" IS NULL THEN 0 ELSE 1 END)
            OR (SELECT count(*) FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id" AND "Kind" = 'AcceptCompany')
              <> (CASE WHEN p."OwnerAcceptedAtUtc" IS NULL THEN 0 ELSE 1 END) THEN
            RAISE EXCEPTION 'M2 acceptance proof is missing' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_AcceptanceProof';
          END IF;
          IF EXISTS (SELECT 1 FROM "DecisoesExcecaoAgenda" a WHERE a."ProposalId" = p."Id" AND a."Kind" IN ('AcceptProfessional','AcceptCompany') AND
            (a."ObservedOwnerId" IS DISTINCT FROM p."OwnerIdAtCreation" OR a."ObservedMembershipId" IS DISTINCT FROM p."MembershipId"
              OR a."ObservedCurrentInvitationId" IS DISTINCT FROM p."CurrentInvitationId" OR a."ObservedRootInvitationId" IS DISTINCT FROM p."RootInvitationId"
              OR (a."Kind" = 'AcceptProfessional' AND (a."ActorId" IS DISTINCT FROM p."ProfessionalId" OR NOT a."ActedAsProfessional"
                OR a."CausalAtUtc" IS DISTINCT FROM p."ProfessionalAcceptedAtUtc"
                OR NOT ((a."FromStatus" = 'AwaitingBoth' AND a."ToStatus" = 'AwaitingOwner')
                  OR (a."FromStatus" = 'AwaitingProfessional' AND a."ToStatus" = 'Effective'))))
              OR (a."Kind" = 'AcceptCompany' AND (a."ActorId" IS DISTINCT FROM p."OwnerIdAtCreation" OR NOT a."ActedAsOwner"
                OR a."CausalAtUtc" IS DISTINCT FROM p."OwnerAcceptedAtUtc"
                OR NOT ((a."FromStatus" = 'AwaitingBoth' AND a."ToStatus" = 'AwaitingProfessional')
                  OR (a."FromStatus" = 'AwaitingOwner' AND a."ToStatus" = 'Effective')))))) THEN
            RAISE EXCEPTION 'M2 acceptance facts differ' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_AcceptanceProof';
          END IF;
          SELECT count(*) INTO terminal_count FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id"
            AND "Kind" IN ('Decline','Withdraw','Expire','Invalidate','Effectivate');
          IF p."Status" <> 'Effective' AND EXISTS (SELECT 1 FROM "DecisoesExcecaoAgenda"
            WHERE "ProposalId" = p."Id" AND "Kind" IN ('AcceptProfessional','AcceptCompany') AND "ToStatus" = 'Effective') THEN
            RAISE EXCEPTION 'M2 final acceptance needs effectuation proof' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_EffectProof';
          END IF;
          expected_pending := CASE WHEN p."ProfessionalAcceptedAtUtc" IS NOT NULL THEN 'AwaitingOwner'
            WHEN p."OwnerAcceptedAtUtc" IS NOT NULL THEN 'AwaitingProfessional' ELSE 'AwaitingBoth' END;
          IF p."Status" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner') THEN
            IF terminal_count <> 0 OR p."Status" <> expected_pending OR EXISTS (SELECT 1 FROM "DecisoesExcecaoAgenda"
              WHERE "ProposalId" = p."Id" AND "Kind" IN ('AcceptProfessional','AcceptCompany') AND "ToStatus" = 'Effective') THEN
              RAISE EXCEPTION 'M2 pending state differs from its proof' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Transition';
            END IF;
            RETURN;
          END IF;
          terminal_kind := CASE p."Status" WHEN 'Effective' THEN 'Effectivate' WHEN 'Declined' THEN 'Decline'
            WHEN 'Withdrawn' THEN 'Withdraw' WHEN 'Expired' THEN 'Expire' ELSE 'Invalidate' END;
          SELECT * INTO d FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id" AND "Kind" = terminal_kind;
          IF terminal_count <> 1 OR NOT FOUND OR d."ToStatus" <> p."Status"
            OR d."CausalAtUtc" IS DISTINCT FROM p."TerminalCausalAtUtc" OR d."RecordedAtUtc" IS DISTINCT FROM p."TerminalAtUtc"
            OR d."ReasonCode" IS DISTINCT FROM p."TerminalReason" THEN
            RAISE EXCEPTION 'M2 terminal proof differs' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_TerminalProof';
          END IF;
          IF p."Status" <> 'Effective' THEN
            IF d."FromStatus" <> expected_pending OR (d."Kind" = 'Decline' AND NOT
              ((d."ActedAsProfessional" AND p."ProfessionalAcceptedAtUtc" IS NULL) OR (d."ActedAsOwner" AND p."OwnerAcceptedAtUtc" IS NULL)))
              OR (d."Kind" = 'Expire' AND (d."ObservedOwnerId" IS NOT NULL OR d."ObservedMembershipId" IS NOT NULL
                OR d."ObservedCurrentInvitationId" IS NOT NULL OR d."ObservedRootInvitationId" IS NOT NULL)) THEN
              RAISE EXCEPTION 'M2 terminal transition is invalid' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_Transition';
            END IF;
            RETURN;
          END IF;
          IF NOT EXISTS (SELECT 1 FROM "DecisoesExcecaoAgenda" a WHERE a."Id" = d."TriggeredByDecisionId" AND a."ProposalId" = p."Id"
            AND a."Kind" IN ('AcceptProfessional','AcceptCompany') AND a."ToStatus" = 'Effective'
            AND a."FromStatus" = d."FromStatus" AND a."ActorId" = d."ActorId" AND a."CausalAtUtc" = d."CausalAtUtc"
            AND a."RecordedAtUtc" = d."RecordedAtUtc" AND a."ActedAsProfessional" = d."ActedAsProfessional"
            AND a."ActedAsOwner" = d."ActedAsOwner" AND a."ObservedOwnerId" = d."ObservedOwnerId"
            AND a."ObservedMembershipId" = d."ObservedMembershipId" AND a."ObservedCurrentInvitationId" = d."ObservedCurrentInvitationId"
            AND a."ObservedRootInvitationId" = d."ObservedRootInvitationId")
            OR (SELECT count(*) FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id"
              AND "Kind" IN ('AcceptProfessional','AcceptCompany') AND "FromStatus" = 'AwaitingBoth') <> 1
            OR (SELECT count(*) FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = p."Id"
              AND "Kind" IN ('AcceptProfessional','AcceptCompany') AND "ToStatus" = 'Effective') <> 1 THEN
            RAISE EXCEPTION 'M2 needs two explicit compatible acceptances' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_EffectProof';
          END IF;
          SELECT * INTO b FROM "AgendamentosContextuais" WHERE "Id" = p."BookingId";
          IF NOT FOUND OR b."CompanyId" IS DISTINCT FROM p."CompanyId" OR b."PersonalOwnerId" IS NOT NULL
            OR b."CustomerId" <> p."CustomerId" OR b."IdentityCustomerId" <> p."IdentityCustomerId"
            OR b."ServiceId" <> p."ServiceId" OR b."ServiceName" <> p."ServiceName" OR b."Price" <> p."Price"
            OR b."DurationMinutes" <> p."DurationMinutes" OR b."CreatedAtUtc" <> p."TerminalCausalAtUtc"
            OR (b."AllowCustomerOverlap" AND NOT p."ConfirmSimultaneous")
            OR (check_origin AND (b."ProfessionalId" <> p."ProfessionalId" OR b."SpaceId" IS DISTINCT FROM p."SpaceId"
              OR b."Date" <> p."Date" OR b."StartTime" <> p."StartTime" OR b."EndTime" <> p."EndTime"
              OR b."StartsAtUtc" <> p."StartsAtUtc" OR b."EndsAtUtc" <> p."EndsAtUtc"))
            OR NOT EXISTS (SELECT 1 FROM "BookingFinancialSnapshots" f WHERE f."BookingId" = b."Id"
              AND f."CompanyId" = p."CompanyId" AND f."PersonalOwnerId" IS NULL AND f."OriginalProfessionalId" = p."ProfessionalId"
              AND (f."State" = p."FinancialTermsState" OR f."FinancialTermsVersionId" IS NOT NULL)
              AND (f."FinancialTermsVersionId" IS NULL OR EXISTS (SELECT 1 FROM "FinancialTermsVersions" v
                WHERE v."Id" = f."FinancialTermsVersionId" AND v."Status" = 'Accepted'
                  AND v."MembershipId" = p."MembershipId" AND v."AgreementInvitationId" = p."RootInvitationId"
                  AND v."VersionNumber" = f."FinancialTermsVersionNumber" AND v."EffectiveFrom" = f."FinancialTermsEffectiveFrom"
                  AND v."EffectiveFrom" <= p."Date" AND v."RequiresAbsenceApproval" = f."RequiresAbsenceApproval"
                  AND v."Currency" IS NOT DISTINCT FROM f."Currency" AND v."RentCents" IS NOT DISTINCT FROM f."RentCents"
                  AND v."RentPeriod" IS NOT DISTINCT FROM f."RentPeriod"
                  AND v."CommissionPercent" IS NOT DISTINCT FROM f."CommissionPercent"
                  AND v."CommissionBasis" IS NOT DISTINCT FROM f."CommissionBasis"
                  AND v."SettlementPeriod" IS NOT DISTINCT FROM f."SettlementPeriod"
                  AND f."State" = CASE WHEN v."Currency" IS NULL THEN 'Unknown' ELSE 'Known' END))
              AND f."CapturedById" = d."ActorId"
              AND f."MembershipId" = p."MembershipId" AND f."AgreementInvitationId" = p."RootInvitationId"
              AND f."OriginalServiceDate" = p."Date" AND f."PriceCents" = p."Price" * 100 AND f."CapturedAtUtc" = p."TerminalCausalAtUtc") THEN
            RAISE EXCEPTION 'M2 booking origin differs from its immutable proof' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_BookingOrigin';
          END IF;
        END; $$;

        CREATE FUNCTION "validate_m2_proposal_trigger"() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
          IF TG_OP = 'INSERT' THEN PERFORM "validate_m2_proposal"(NEW."Id", true);
          ELSE PERFORM "validate_m2_proposal"(NEW."Id", OLD."Status" <> 'Effective' AND NEW."Status" = 'Effective'); END IF;
          RETURN NEW;
        END; $$;
        CREATE CONSTRAINT TRIGGER "CT_M2_ProposalProof" AFTER INSERT OR UPDATE ON "PropostasExcecaoAgenda"
          DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "validate_m2_proposal_trigger"();
        CREATE FUNCTION "validate_m2_decision_trigger"() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN PERFORM "validate_m2_proposal"(NEW."ProposalId", NEW."Kind" = 'Effectivate'); RETURN NEW; END; $$;
        CREATE CONSTRAINT TRIGGER "CT_M2_DecisionProof" AFTER INSERT ON "DecisoesExcecaoAgenda"
          DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "validate_m2_decision_trigger"();
        CREATE FUNCTION "validate_m2_identity_member_trigger"() RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE target_id uuid;
        BEGIN
          FOR target_id IN SELECT "Id" FROM "PropostasExcecaoAgenda" WHERE "CustomerId" = NEW."CustomerId" LOOP
            PERFORM "validate_m2_proposal"(target_id, false);
          END LOOP;
          RETURN NEW;
        END; $$;
        CREATE CONSTRAINT TRIGGER "CT_M2_IdentityProjection" AFTER INSERT OR UPDATE ON "CustomerIdentityMergeMember"
          DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "validate_m2_identity_member_trigger"();

        CREATE FUNCTION "validate_m2_booking_trigger"() RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE target_id uuid;
        BEGIN
          FOR target_id IN SELECT "Id" FROM "PropostasExcecaoAgenda" WHERE "BookingId" = NEW."Id" LOOP
            PERFORM "validate_m2_proposal"(target_id, false);
          END LOOP;
          RETURN NEW;
        END; $$;
        CREATE CONSTRAINT TRIGGER "CT_M2_BookingOrigin" AFTER UPDATE ON "AgendamentosContextuais"
          DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "validate_m2_booking_trigger"();

        CREATE FUNCTION "guard_m2_financial_snapshot_write"() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
          IF EXISTS (SELECT 1 FROM "PropostasExcecaoAgenda" WHERE "BookingId" = OLD."BookingId") THEN
            RAISE EXCEPTION 'M2 financial origin is immutable' USING ERRCODE = '23514', CONSTRAINT = 'CK_M2_BookingOrigin';
          END IF;
          IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
          RETURN NEW;
        END; $$;
        CREATE TRIGGER "TR_M2_FinancialOrigin" BEFORE UPDATE OR DELETE ON "BookingFinancialSnapshots"
          FOR EACH ROW EXECUTE FUNCTION "guard_m2_financial_snapshot_write"();
        """;

    internal const string Down = """
        DO $$ BEGIN
          IF EXISTS (SELECT 1 FROM "PropostasExcecaoAgenda") OR EXISTS (SELECT 1 FROM "DecisoesExcecaoAgenda") THEN
            RAISE EXCEPTION 'M2 history prevents destructive rollback';
          END IF;
        END; $$;
        DROP TRIGGER "TR_M2_FinancialOrigin" ON "BookingFinancialSnapshots";
        DROP TRIGGER "CT_M2_BookingOrigin" ON "AgendamentosContextuais";
        DROP TRIGGER "CT_M2_IdentityProjection" ON "CustomerIdentityMergeMember";
        DROP TRIGGER "CT_M2_DecisionProof" ON "DecisoesExcecaoAgenda";
        DROP TRIGGER "CT_M2_ProposalProof" ON "PropostasExcecaoAgenda";
        DROP TRIGGER "TR_M2_DecisionWrite" ON "DecisoesExcecaoAgenda";
        DROP TRIGGER "TR_M2_ProposalWrite" ON "PropostasExcecaoAgenda";
        DROP FUNCTION "validate_m2_identity_member_trigger"();
        DROP FUNCTION "guard_m2_financial_snapshot_write"();
        DROP FUNCTION "validate_m2_booking_trigger"();
        DROP FUNCTION "validate_m2_decision_trigger"();
        DROP FUNCTION "validate_m2_proposal_trigger"();
        DROP FUNCTION "validate_m2_proposal"(uuid, boolean);
        DROP FUNCTION "guard_m2_decision_write"();
        DROP FUNCTION "guard_m2_proposal_write"();
        """;
}
