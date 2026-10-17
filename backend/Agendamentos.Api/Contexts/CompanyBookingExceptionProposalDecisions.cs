using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CompanyBookingExceptionDecisionResult(CompanyBookingExceptionProposalDto? Proposal, string? ConflictCode);

public sealed partial class CompanyBookingExceptionProposalService
{
    public async Task<CompanyBookingExceptionDecisionResult> DecideAsync(PersonalExportCredential credential,
        Guid companyId, Guid proposalId, CompanyBookingExceptionDecisionKind kind,
        CompanyBookingExceptionCommandInput input, CancellationToken ct)
    {
        if (companyId == Guid.Empty || proposalId == Guid.Empty || input.CommandId is null || input.CommandId == Guid.Empty ||
            input.FactsDigest is not { Length: 64 } || input.FactsDigest.Any(x => !char.IsAsciiHexDigit(x)) ||
            kind is not (CompanyBookingExceptionDecisionKind.Decline or CompanyBookingExceptionDecisionKind.Withdraw or
                CompanyBookingExceptionDecisionKind.AcceptProfessional or CompanyBookingExceptionDecisionKind.AcceptCompany))
            throw BusinessException.Invalid();
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = "m2-command-v1",
            kind = kind.ToString(),
            companyId = companyId.ToString("N"),
            proposalId = proposalId.ToString("N"),
            factsDigest = input.FactsDigest
        })));
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await LockCredentialAsync(db, credential, ct);
            await credential.VerifyAsync(db, clock, ct);
            var replay = await OwnCommandAsync(db, credential.Actor, input.CommandId.Value, ct);
            if (replay is not null)
            {
                var dto = await ReplayAsync(db, credential, replay, companyId, hash, ct);
                await transaction.CommitAsync(ct);
                return new(dto, null);
            }
            var p = await db.CompanyBookingExceptionProposals.FromSqlInterpolated($"""
                SELECT * FROM "PropostasExcecaoAgenda" WHERE "Id" = {proposalId} AND "CompanyId" = {companyId} FOR UPDATE
                """).SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
            if (!await VisibleAsync(db, credential.Actor, p, ct)) throw BusinessException.NotFound();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Empresas\" WHERE \"Id\" = {companyId} FOR SHARE", ct);
            var owner = await db.Empresas.Where(x => x.Id == companyId).Select(x => x.ProprietarioId).SingleAsync(ct);
            var member = await db.VinculosEmpresa.AsNoTracking().SingleOrDefaultAsync(x =>
                x.EmpresaId == companyId && x.UsuarioId == p.ProfessionalId, ct);
            var asProfessional = credential.Actor == p.ProfessionalId && member?.Estado == EstadoVinculo.Ativo &&
                member.Papel == PapelVinculo.Profissional;
            var asOwner = credential.Actor == owner;
            var acceptProfessional = kind == CompanyBookingExceptionDecisionKind.AcceptProfessional;
            var acceptCompany = kind == CompanyBookingExceptionDecisionKind.AcceptCompany;
            var accepting = acceptProfessional || acceptCompany;
            if (!asProfessional && !asOwner || acceptProfessional && !asProfessional || acceptCompany && !asOwner)
                throw new BusinessException(403, "M2_LADO_NAO_AUTORIZADO", "A decisão exige uma das partes atuais da proposta.");
            if (!string.Equals(input.FactsDigest, p.FactsDigest, StringComparison.Ordinal) ||
                p.FactsDigest != CompanyBookingExceptionDigests.Facts(p)) throw Conflict("M2_FATOS_DIVERGENTES");
            if (!Pending(p.Status)) throw Conflict("M2_PROPOSTA_ENCERRADA");
            if (acceptProfessional && p.ProfessionalAcceptedAtUtc is not null || acceptCompany && p.OwnerAcceptedAtUtc is not null)
                throw Conflict("M2_LADO_JA_ACEITO");
            var reason = await EffectiveReasonAsync(db, p, ct);
            Guid? root = null;
            if (reason != "EXPIRADA" && member is not null)
            {
                try
                {
                    root = (await new FinancialTermsService(db, clock, agendaClock, contexts)
                        .ResolveForBookingAsync(member, p.Date, ct)).AgreementInvitationId;
                }
                catch (BusinessException error) when (error.Status == 409) { }
            }
            PreparedExceptionBooking? prepared = null;
            BusinessException? unavailable = null;
            var finalAcceptance = acceptProfessional && p.OwnerAcceptedAtUtc is not null ||
                acceptCompany && p.ProfessionalAcceptedAtUtc is not null;
            if (reason is null && finalAcceptance)
            {
                try { prepared = await PrepareBookingAsync(db, credential.Actor, p, member!, ct); }
                catch (BusinessException error) when (error.Status == 409) { unavailable = error; }
            }
            await using (var fresh = await contexts.CreateDbContextAsync(ct))
                await credential.VerifyAsync(fresh, clock, ct);
            var now = CompanyBookingExceptionDigests.PersistedInstant(clock.GetUtcNow().UtcDateTime);
            if (now < p.CreatedAtUtc || p.ProfessionalAcceptedAtUtc is DateTime professionalAt && now < professionalAt ||
                p.OwnerAcceptedAtUtc is DateTime ownerAt && now < ownerAt)
                throw Conflict("M2_CONCORRENCIA_REVALIDAR");
            var expired = now >= p.StartsAtUtc;
            if (reason == "EXPIRADA" && !expired) throw Conflict("M2_CONCORRENCIA_REVALIDAR");
            var invalidated = reason is not null && !expired;
            if (!expired && unavailable is not null) throw unavailable;
            if (!expired && prepared is not null && !prepared.CanOperate(now)) throw Conflict("ASSINATURA_INATIVA");
            if (expired && prepared is not null)
            {
                db.Entry(prepared.Snapshot).State = EntityState.Detached;
                db.Entry(prepared.Booking).State = EntityState.Detached;
                prepared = null;
            }
            if (!expired && !invalidated && kind == CompanyBookingExceptionDecisionKind.Decline &&
                !(asProfessional && p.ProfessionalAcceptedAtUtc is null || asOwner && p.OwnerAcceptedAtUtc is null))
                throw Conflict("M2_ACAO_INCOMPATIVEL");
            var from = p.Status;
            p.Status = expired ? CompanyBookingExceptionStatus.Expired : invalidated ? CompanyBookingExceptionStatus.Invalidated
                : accepting ? finalAcceptance ? CompanyBookingExceptionStatus.Effective
                    : acceptProfessional ? CompanyBookingExceptionStatus.AwaitingOwner : CompanyBookingExceptionStatus.AwaitingProfessional
                : kind == CompanyBookingExceptionDecisionKind.Decline ? CompanyBookingExceptionStatus.Declined : CompanyBookingExceptionStatus.Withdrawn;
            if (accepting && !expired && !invalidated)
            {
                if (acceptProfessional) p.ProfessionalAcceptedAtUtc = now;
                else p.OwnerAcceptedAtUtc = now;
            }
            p.TerminalAtUtc = Pending(p.Status) ? null : now;
            p.TerminalCausalAtUtc = Pending(p.Status) ? null : expired ? p.StartsAtUtc : now;
            p.TerminalReason = invalidated ? reason : null;
            var decisionKind = expired ? CompanyBookingExceptionDecisionKind.Expire
                : invalidated ? CompanyBookingExceptionDecisionKind.Invalidate : kind;
            var decision = new CompanyBookingExceptionDecision
            {
                ProposalId = p.Id,
                Kind = decisionKind,
                ActorId = expired ? null : credential.Actor,
                CommandId = expired || invalidated ? null : input.CommandId,
                PayloadHash = expired || invalidated ? null : hash,
                FactsDigest = p.FactsDigest,
                ActedAsProfessional = !expired && asProfessional,
                ActedAsOwner = !expired && asOwner,
                ObservedOwnerId = expired ? null : owner,
                ObservedMembershipId = expired ? null : member?.Id,
                ObservedCurrentInvitationId = expired ? null : member?.AcceptedInvitationId,
                ObservedRootInvitationId = expired ? null : root,
                FromStatus = from,
                ToStatus = p.Status,
                ReasonCode = p.TerminalReason,
                CausalAtUtc = p.TerminalCausalAtUtc ?? now,
                RecordedAtUtc = now
            };
            db.CompanyBookingExceptionDecisions.Add(decision);
            var action = decisionKind switch
            {
                CompanyBookingExceptionDecisionKind.Expire => "ExcecaoAgenda.Expirada",
                CompanyBookingExceptionDecisionKind.Invalidate => "ExcecaoAgenda.Invalidada",
                CompanyBookingExceptionDecisionKind.Decline => "ExcecaoAgenda.Recusada",
                CompanyBookingExceptionDecisionKind.AcceptProfessional => "ExcecaoAgenda.AceitaProfissional",
                CompanyBookingExceptionDecisionKind.AcceptCompany => "ExcecaoAgenda.AceitaEmpresa",
                _ => "ExcecaoAgenda.Desistida"
            };
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = expired ? null : credential.Actor,
                EmpresaId = companyId,
                ResourceId = p.Id,
                Action = action,
                OccurredAt = decision.CausalAtUtc
            });
            if (prepared is not null && p.Status == CompanyBookingExceptionStatus.Effective)
                Effectivate(db, credential.Actor, p, decision, prepared, now);
            await using (var fresh = await contexts.CreateDbContextAsync(ct))
                await credential.VerifyAsync(fresh, clock, ct);
            await db.SaveChangesAsync(ct);
            await db.Entry(p).ReloadAsync(ct);
            var result = expired || invalidated ? null : await MapAsync(db, credential.Actor, p, ct);
            await transaction.CommitAsync(ct);
            return new(result, expired ? "M2_PROPOSTA_EXPIRADA" : invalidated ? "M2_PROPOSTA_INVALIDADA" : null);
        }
        catch (Exception error) when (Concurrent(error))
        {
            await transaction.DisposeAsync();
            await using var reconcile = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(reconcile, clock, ct);
            var applied = await OwnCommandAsync(reconcile, credential.Actor, input.CommandId.Value, ct);
            if (applied is not null) return new(await ReplayAsync(reconcile, credential, applied, companyId, hash, ct), null);
            throw Conflict(HasSqlState(error, PostgresErrorCodes.ExclusionViolation)
                ? "M2_HORARIO_INDISPONIVEL" : "M2_CONCORRENCIA_REVALIDAR");
        }
    }
}
