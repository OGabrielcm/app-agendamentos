using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Agendamentos.Api.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Companies;

public sealed partial class ProfessionalAuditService
{
    private static readonly string[] M2ProposalActions =
    [
        "ExcecaoAgenda.Proposta", "ExcecaoAgenda.AceitaProfissional", "ExcecaoAgenda.AceitaEmpresa",
        "ExcecaoAgenda.Recusada", "ExcecaoAgenda.Desistida", "ExcecaoAgenda.Expirada",
        "ExcecaoAgenda.Invalidada", "ExcecaoAgenda.Efetivada"
    ];

    private static readonly IReadOnlyDictionary<CompanyBookingExceptionDecisionKind, string> M2DecisionActions =
        new Dictionary<CompanyBookingExceptionDecisionKind, string>
        {
            [CompanyBookingExceptionDecisionKind.Create] = "ExcecaoAgenda.Proposta",
            [CompanyBookingExceptionDecisionKind.AcceptProfessional] = "ExcecaoAgenda.AceitaProfissional",
            [CompanyBookingExceptionDecisionKind.AcceptCompany] = "ExcecaoAgenda.AceitaEmpresa",
            [CompanyBookingExceptionDecisionKind.Decline] = "ExcecaoAgenda.Recusada",
            [CompanyBookingExceptionDecisionKind.Withdraw] = "ExcecaoAgenda.Desistida",
            [CompanyBookingExceptionDecisionKind.Expire] = "ExcecaoAgenda.Expirada",
            [CompanyBookingExceptionDecisionKind.Invalidate] = "ExcecaoAgenda.Invalidada",
            [CompanyBookingExceptionDecisionKind.Effectivate] = "ExcecaoAgenda.Efetivada"
        };

    private async Task<List<ScopedEvent>> M2EventsAsync(AppDbContext db, Guid actor, Guid companyId,
        Agreement agreement, DateTime queriedAt, CancellationToken ct)
    {
        var invalidStatus = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "PropostasExcecaoAgenda"
            WHERE "CompanyId" = {companyId} AND "ProfessionalId" = {actor}
              AND "Status" NOT IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner','Effective','Declined','Withdrawn','Expired','Invalidated')
            """).AnyAsync(ct);
        if (invalidStatus) throw Inconsistent();
        var invalidDecision = await db.Database.SqlQuery<Guid>($"""
            SELECT d."Id" AS "Value" FROM "DecisoesExcecaoAgenda" d
            JOIN "PropostasExcecaoAgenda" p ON p."Id" = d."ProposalId"
            WHERE p."CompanyId" = {companyId} AND p."ProfessionalId" = {actor}
              AND (d."Kind" NOT IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw','Expire','Invalidate','Effectivate')
                OR d."FromStatus" NOT IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner')
                OR d."ToStatus" NOT IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner','Effective','Declined','Withdrawn','Expired','Invalidated'))
            """).AnyAsync(ct);
        if (invalidDecision) throw Inconsistent();

        var invalidMembership = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "VinculosEmpresa"
            WHERE "EmpresaId" = {companyId} AND "UsuarioId" = {actor}
              AND ("Papel" NOT IN ('Atendente','Profissional') OR "Estado" NOT IN ('Pendente','Ativo','Encerrado'))
            """).AnyAsync(ct);
        if (invalidMembership) throw Inconsistent();

        var proposals = await db.CompanyBookingExceptionProposals.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.ProfessionalId == actor).ToListAsync(ct);
        if (proposals.Count == 0) return [];

        var proposalIds = proposals.Select(x => x.Id).ToArray();
        var proposalCustomerIds = proposals.SelectMany(x => new[] { x.CustomerId, x.IdentityCustomerId }).Distinct().ToArray();
        var invalidIdentity = await db.Database.SqlQuery<Guid>($"""
            SELECT m."CustomerId" AS "Value" FROM "CustomerIdentityMergeMember" m
            JOIN "RevisoesClientesSemelhantes" r ON r."Id" = m."ReviewId"
            JOIN "ClientesContextuais" c ON c."Id" = m."CustomerId"
            WHERE c."CompanyId" = {companyId} AND m."CustomerId" = ANY ({proposalCustomerIds})
              AND (m."Role" NOT IN ('Source','Survivor') OR r."Status" NOT IN ('Pending','Different','Merged'))
            """).AnyAsync(ct);
        if (invalidIdentity) throw Inconsistent();
        var proposalResourceIds = proposalIds.Select(x => (Guid?)x).ToArray();
        var decisions = await db.CompanyBookingExceptionDecisions.AsNoTracking()
            .Where(x => proposalIds.Contains(x.ProposalId)).ToListAsync(ct);
        var proposalAuditRows = await db.AuditEvents.AsNoTracking()
            .Where(x => proposalResourceIds.Contains(x.ResourceId)).ToListAsync(ct);

        var membershipIds = proposals.Select(x => x.MembershipId).Distinct().ToArray();
        var invalidReferencedMembership = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "VinculosEmpresa"
            WHERE "Id" = ANY ({membershipIds})
              AND ("Papel" NOT IN ('Atendente','Profissional') OR "Estado" NOT IN ('Pendente','Ativo','Encerrado'))
            """).AnyAsync(ct);
        if (invalidReferencedMembership) throw Inconsistent();
        var memberships = await db.VinculosEmpresa.AsNoTracking()
            .Where(x => membershipIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);
        var invitations = await LoadM2InvitationsAsync(db, actor, companyId, proposals, ct);
        var decisionsByProposal = decisions.GroupBy(x => x.ProposalId).ToDictionary(x => x.Key, x => x.ToArray());
        var eventsByProposal = proposalAuditRows.Where(x => x.ResourceId is not null)
            .GroupBy(x => x.ResourceId!.Value).ToDictionary(x => x.Key, x => x.ToArray());
        var acceptedBookings = new Dictionary<Guid, (CompanyBookingExceptionProposal Proposal,
            CompanyBookingExceptionDecision Effectuation, CompanyBookingExceptionDecision FinalAcceptance)>();
        var output = new List<ScopedEvent>();

        foreach (var proposal in proposals)
        {
            if (!memberships.TryGetValue(proposal.MembershipId, out var membership) ||
                membership.EmpresaId != proposal.CompanyId || membership.UsuarioId != proposal.ProfessionalId ||
                membership.Papel != PapelVinculo.Profissional)
                throw Inconsistent();
            var invitationPath = await ValidateM2InvitationPathAsync(db, actor, companyId, proposal,
                invitations, queriedAt, ct);
            var rootIsCurrent = proposal.RootInvitationId == agreement.Root.Id;
            if (rootIsCurrent && (proposal.MembershipId != agreement.MembershipId ||
                !agreement.InvitationIds.Contains(proposal.CurrentInvitationId) || !invitationPath))
                throw Inconsistent();
            if (!rootIsCurrent && !invitationPath) throw Inconsistent();

            try
            {
                if (proposal.ContractVersion != CompanyBookingExceptionDigests.ContractVersion ||
                    proposal.FactsDigest != CompanyBookingExceptionDigests.Facts(proposal))
                    throw Inconsistent();
                if (!await db.ContextCustomers.AsNoTracking().AnyAsync(x => x.Id == proposal.CustomerId &&
                        x.CompanyId == companyId && x.PersonalOwnerId == null, ct) ||
                    !await db.ContextCustomers.AsNoTracking().AnyAsync(x => x.Id == proposal.IdentityCustomerId &&
                        x.CompanyId == companyId && x.PersonalOwnerId == null, ct)) throw Inconsistent();
            }
            catch (BusinessException error) when (error.Status == 409) { throw Inconsistent(); }
            catch (ArgumentException) { throw Inconsistent(); }

            var rows = eventsByProposal.TryGetValue(proposal.Id, out var foundRows) ? foundRows : [];
            if (rows.Any(x => !M2ProposalActions.Contains(x.Action) || x.EmpresaId != companyId || x.OccurredAt > queriedAt))
                throw Inconsistent();
            var proposalDecisions = decisionsByProposal.TryGetValue(proposal.Id, out var foundDecisions)
                ? foundDecisions : [];
            await ValidateObservedIdentityReviewAsync(db, proposal, proposalDecisions, ct);
            var validated = ValidateM2Decisions(proposal, proposalDecisions, rows, queriedAt);
            if (rootIsCurrent)
            {
                foreach (var pair in validated.ProposalEvents)
                    output.Add(ProjectM2Event(pair.Event, actor, "excecao_pontual"));
            }
            if (validated.Effectuation is not null)
            {
                if (!acceptedBookings.TryAdd(proposal.BookingId!.Value,
                    (proposal, validated.Effectuation, validated.FinalAcceptance!)))
                    throw Inconsistent();
            }
        }

        if (acceptedBookings.Count == 0) return output;
        var bookingIds = acceptedBookings.Keys.ToArray();
        var invalidBookingStatus = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "AgendamentosContextuais"
            WHERE "Id" = ANY ({bookingIds}) AND "Status" NOT IN ('Agendado','Concluido','Cancelado','NaoCompareceu')
            """).AnyAsync(ct);
        var invalidFinancialState = await db.Database.SqlQuery<Guid>($"""
            SELECT f."BookingId" AS "Value" FROM "BookingFinancialSnapshots" f
            WHERE f."BookingId" = ANY ({bookingIds}) AND f."State" NOT IN ('Known','Unknown','Personal')
            """).AnyAsync(ct);
        var invalidFinancialVersionStatus = await db.Database.SqlQuery<Guid>($"""
            SELECT f."BookingId" AS "Value" FROM "BookingFinancialSnapshots" f
            JOIN "FinancialTermsVersions" v ON v."Id" = f."FinancialTermsVersionId"
            WHERE f."BookingId" = ANY ({bookingIds}) AND v."Status" NOT IN ('Pending','Accepted','Declined','Revoked')
            """).AnyAsync(ct);
        var invalidBookingChangeStatus = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "PropostasMudancaAtendimento"
            WHERE "BookingId" = ANY ({bookingIds})
              AND "Status" NOT IN ('Pending','Accepted','Rejected','Expired','Invalidated')
            """).AnyAsync(ct);
        if (invalidBookingStatus || invalidFinancialState || invalidFinancialVersionStatus || invalidBookingChangeStatus)
            throw Inconsistent();

        var bookings = await db.ContextBookings.AsNoTracking().Where(x => bookingIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);
        var bookingResourceIds = bookingIds.Select(x => (Guid?)x).ToArray();
        var bookingEvents = await db.AuditEvents.AsNoTracking()
            .Where(x => bookingResourceIds.Contains(x.ResourceId) &&
                (x.Action == "AgendamentoEmpresa.Criado" || x.Action == "AgendamentoEmpresa.SimultaneidadeConfirmada"))
            .ToListAsync(ct);
        var bookingEventsByResource = bookingEvents.Where(x => x.ResourceId is not null)
            .GroupBy(x => x.ResourceId!.Value).ToDictionary(x => x.Key, x => x.ToArray());
        var linkedProposalIds = await db.CompanyBookingExceptionProposals.AsNoTracking()
            .Where(x => x.BookingId != null && bookingIds.Contains(x.BookingId.Value))
            .GroupBy(x => x.BookingId!.Value).Select(x => new { BookingId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.BookingId, x => x.Count, ct);

        foreach (var (bookingId, source) in acceptedBookings)
        {
            if (!bookings.TryGetValue(bookingId, out var booking) ||
                !bookingEventsByResource.TryGetValue(bookingId, out var rows) ||
                linkedProposalIds.GetValueOrDefault(bookingId) != 1)
                throw Inconsistent();
            var proposal = source.Proposal;
            var effectuation = source.Effectuation;
            var finalAcceptance = source.FinalAcceptance;
            var createdEvent = SingleBookingEvent(rows, "AgendamentoEmpresa.Criado");
            EnsureM2BookingEvent(createdEvent, proposal, booking!, effectuation, finalAcceptance);
            var simultaneous = rows.Where(x => x.Action == "AgendamentoEmpresa.SimultaneidadeConfirmada").ToArray();
            if (booking.AllowCustomerOverlap)
            {
                if (!proposal.ConfirmSimultaneous || simultaneous.Length != 1) throw Inconsistent();
                EnsureM2BookingEvent(simultaneous[0], proposal, booking!, effectuation, finalAcceptance);
                if (proposal.RootInvitationId == agreement.Root.Id)
                    output.Add(ProjectM2Event(simultaneous[0], actor, "atendimento"));
            }
            else if (simultaneous.Length != 0) throw Inconsistent();

            await ValidateM2BookingSourceAsync(db, proposal, booking!, finalAcceptance, effectuation, ct);
        }

        return output;
    }

    private static async Task<Dictionary<Guid, M2Invitation>> LoadM2InvitationsAsync(AppDbContext db, Guid actor,
        Guid companyId, IReadOnlyCollection<CompanyBookingExceptionProposal> proposals, CancellationToken ct)
    {
        var rows = await db.CompanyInvitations.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.InviteeId == actor)
            .Select(x => new M2Invitation(x.Id, x.CompanyId, x.InviteeId,
                x.Role == PapelVinculo.Profissional ? PapelVinculo.Profissional : PapelVinculo.Atendente,
                x.Status == InvitationStatus.Pending ? InvitationStatus.Pending :
                    x.Status == InvitationStatus.Accepted ? InvitationStatus.Accepted :
                    x.Status == InvitationStatus.Declined ? InvitationStatus.Declined :
                    x.Status == InvitationStatus.Revoked ? InvitationStatus.Revoked :
                    x.Status == InvitationStatus.Superseded ? InvitationStatus.Superseded : (InvitationStatus)(-1),
                x.CreatedAtUtc, x.ExpiresAtUtc, x.ResolvedAtUtc, x.ReplacesInvitationId)).ToListAsync(ct);
        var result = rows.ToDictionary(x => x.Id);
        foreach (var id in proposals.SelectMany(x => new[] { x.CurrentInvitationId, x.RootInvitationId }).Distinct())
        {
            if (result.ContainsKey(id)) continue;
            var invitation = await db.CompanyInvitations.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new M2Invitation(x.Id, x.CompanyId, x.InviteeId,
                    x.Role == PapelVinculo.Profissional ? PapelVinculo.Profissional : PapelVinculo.Atendente,
                    x.Status == InvitationStatus.Pending ? InvitationStatus.Pending :
                        x.Status == InvitationStatus.Accepted ? InvitationStatus.Accepted :
                        x.Status == InvitationStatus.Declined ? InvitationStatus.Declined :
                        x.Status == InvitationStatus.Revoked ? InvitationStatus.Revoked :
                        x.Status == InvitationStatus.Superseded ? InvitationStatus.Superseded : (InvitationStatus)(-1),
                    x.CreatedAtUtc, x.ExpiresAtUtc, x.ResolvedAtUtc, x.ReplacesInvitationId))
                .SingleOrDefaultAsync(ct);
            if (invitation is not null) result[id] = invitation;
        }
        return result;
    }

    private static async Task<bool> ValidateM2InvitationPathAsync(AppDbContext db, Guid actor, Guid companyId,
        CompanyBookingExceptionProposal proposal, Dictionary<Guid, M2Invitation> invitations,
        DateTime queriedAt, CancellationToken ct)
    {
        var path = new List<M2Invitation>();
        var seen = new HashSet<Guid>();
        var currentId = proposal.CurrentInvitationId;
        while (true)
        {
            if (!seen.Add(currentId)) throw Inconsistent();
            if (!invitations.TryGetValue(currentId, out var invitation))
            {
                invitation = await db.CompanyInvitations.AsNoTracking().Where(x => x.Id == currentId)
                    .Select(x => new M2Invitation(x.Id, x.CompanyId, x.InviteeId,
                        x.Role == PapelVinculo.Profissional ? PapelVinculo.Profissional : PapelVinculo.Atendente,
                        x.Status == InvitationStatus.Pending ? InvitationStatus.Pending :
                            x.Status == InvitationStatus.Accepted ? InvitationStatus.Accepted :
                            x.Status == InvitationStatus.Declined ? InvitationStatus.Declined :
                            x.Status == InvitationStatus.Revoked ? InvitationStatus.Revoked :
                            x.Status == InvitationStatus.Superseded ? InvitationStatus.Superseded : (InvitationStatus)(-1),
                        x.CreatedAtUtc, x.ExpiresAtUtc, x.ResolvedAtUtc, x.ReplacesInvitationId))
                    .SingleOrDefaultAsync(ct) ?? throw Inconsistent();
                invitations[currentId] = invitation;
            }
            if (invitation.CompanyId != companyId || invitation.InviteeId != actor ||
                invitation.Role != PapelVinculo.Profissional) throw Inconsistent();
            ValidateInvitation(new Invitation(invitation.Id, invitation.Role, invitation.Status,
                invitation.CreatedAtUtc, invitation.ExpiresAtUtc, invitation.ResolvedAtUtc,
                invitation.ReplacesInvitationId), queriedAt);
            if (invitation.Status is not (InvitationStatus.Accepted or InvitationStatus.Superseded) ||
                invitation.ResolvedAtUtc is null || invitation.ResolvedAtUtc > proposal.CreatedAtUtc)
                throw Inconsistent();
            path.Add(invitation);
            if (currentId == proposal.RootInvitationId) break;
            if (invitation.ReplacesInvitationId is not Guid previousId) throw Inconsistent();
            if (!invitations.TryGetValue(previousId, out var previous))
            {
                previous = await db.CompanyInvitations.AsNoTracking().Where(x => x.Id == previousId)
                    .Select(x => new M2Invitation(x.Id, x.CompanyId, x.InviteeId,
                        x.Role == PapelVinculo.Profissional ? PapelVinculo.Profissional : PapelVinculo.Atendente,
                        x.Status == InvitationStatus.Pending ? InvitationStatus.Pending :
                            x.Status == InvitationStatus.Accepted ? InvitationStatus.Accepted :
                            x.Status == InvitationStatus.Declined ? InvitationStatus.Declined :
                            x.Status == InvitationStatus.Revoked ? InvitationStatus.Revoked :
                            x.Status == InvitationStatus.Superseded ? InvitationStatus.Superseded : (InvitationStatus)(-1),
                        x.CreatedAtUtc, x.ExpiresAtUtc, x.ResolvedAtUtc, x.ReplacesInvitationId))
                    .SingleOrDefaultAsync(ct) ?? throw Inconsistent();
                invitations[previousId] = previous;
            }
            if (previous.CompanyId != companyId || previous.InviteeId != actor ||
                previous.Role != PapelVinculo.Profissional || previous.ResolvedAtUtc is null ||
                invitation.CreatedAtUtc < previous.ResolvedAtUtc || invitation.ResolvedAtUtc < previous.ResolvedAtUtc ||
                previous.Status != InvitationStatus.Superseded) throw Inconsistent();
            currentId = previousId;
        }
        var root = path[^1];
        if (root.ReplacesInvitationId is not null || root.Id != proposal.RootInvitationId) throw Inconsistent();
        return true;
    }

    private async Task ValidateObservedIdentityReviewAsync(AppDbContext db,
        CompanyBookingExceptionProposal proposal, IReadOnlyCollection<CompanyBookingExceptionDecision> decisions,
        CancellationToken ct)
    {
        var create = decisions.SingleOrDefault(x => x.Kind == CompanyBookingExceptionDecisionKind.Create);
        if (create?.ObservedIdentityReviewId is not Guid reviewId) return;
        var evidence = await (from member in db.CustomerIdentityMergeMembers.AsNoTracking()
                              join review in db.CustomerDuplicateReviews.AsNoTracking() on member.ReviewId equals review.Id
                              where member.CustomerId == proposal.CustomerId && member.ReviewId == reviewId
                              select new
                              {
                                  member.Role,
                                  review.CompanyId,
                                  review.PersonalOwnerId,
                                  review.FirstCustomerId,
                                  review.SecondCustomerId,
                                  review.CreatedAtUtc,
                                  review.Status
                              }).SingleOrDefaultAsync(ct);
        if (evidence is null || evidence.CompanyId != proposal.CompanyId || evidence.PersonalOwnerId is not null ||
            evidence.CreatedAtUtc > proposal.CreatedAtUtc ||
            evidence.FirstCustomerId != proposal.CustomerId && evidence.SecondCustomerId != proposal.CustomerId ||
            evidence.Role is not (CustomerIdentityMergeRole.Source or CustomerIdentityMergeRole.Survivor) ||
            evidence.Status is not (CustomerDuplicateReviewStatus.Pending or CustomerDuplicateReviewStatus.Different or
                CustomerDuplicateReviewStatus.Merged)) throw Inconsistent();
    }

    private static M2DecisionValidation ValidateM2Decisions(CompanyBookingExceptionProposal proposal,
        IReadOnlyCollection<CompanyBookingExceptionDecision> decisions, IReadOnlyCollection<AuditEvent> events,
        DateTime queriedAt)
    {
        if (proposal.Id == Guid.Empty || proposal.CompanyId == Guid.Empty || proposal.ProfessionalId == Guid.Empty ||
            proposal.MembershipId == Guid.Empty || proposal.CurrentInvitationId == Guid.Empty ||
            proposal.RootInvitationId == Guid.Empty || proposal.OwnerIdAtCreation == Guid.Empty ||
            proposal.CustomerId == Guid.Empty || proposal.IdentityCustomerId == Guid.Empty ||
            proposal.SpaceId == Guid.Empty || proposal.ServiceId == Guid.Empty ||
            proposal.CreatedById == Guid.Empty || proposal.CreatedAtUtc >= proposal.StartsAtUtc ||
            proposal.StartsAtUtc >= proposal.EndsAtUtc || proposal.StartTime >= proposal.EndTime ||
            proposal.StartTime.Ticks % TimeSpan.TicksPerMinute != 0 || proposal.EndTime.Ticks % TimeSpan.TicksPerMinute != 0 ||
            proposal.CreatedAtUtc > queriedAt ||
            proposal.DurationMinutes is < 1 or > 1439 || proposal.Price < 0 ||
            string.IsNullOrWhiteSpace(proposal.ServiceName) || proposal.FinancialTermsState is not ("Known" or "Unknown") ||
            !IsUpperHex(proposal.PreviewDigest, 64) || !IsUpperHex(proposal.FactsDigest, 64) ||
            proposal.Status is not (CompanyBookingExceptionStatus.AwaitingBoth or CompanyBookingExceptionStatus.AwaitingProfessional or
                CompanyBookingExceptionStatus.AwaitingOwner or CompanyBookingExceptionStatus.Effective or CompanyBookingExceptionStatus.Declined or
                CompanyBookingExceptionStatus.Withdrawn or CompanyBookingExceptionStatus.Expired or CompanyBookingExceptionStatus.Invalidated))
            throw Inconsistent();
        EnsureProposalInterval(proposal);

        var byKind = decisions.GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => x.ToArray());
        if (byKind.Any(x => !M2DecisionActions.ContainsKey(x.Key)) || byKind.Values.Any(x => x.Length != 1) ||
            decisions.Any(x => x.Id == Guid.Empty || x.RecordedAtUtc > queriedAt || x.CausalAtUtc > x.RecordedAtUtc ||
                x.TriggeredByDecisionId == Guid.Empty || x.CommandId == Guid.Empty || x.ActorId == Guid.Empty) ||
            !byKind.TryGetValue(CompanyBookingExceptionDecisionKind.Create, out var creationRows)) throw Inconsistent();
        CompanyBookingExceptionDecision Decision(CompanyBookingExceptionDecisionKind kind) =>
            byKind.TryGetValue(kind, out var found) ? found[0] : throw Inconsistent();
        var create = creationRows[0];
        ValidateM2DigestAndDecision(proposal, create);
        if (create.FromStatus != CompanyBookingExceptionStatus.AwaitingBoth || create.ToStatus != CompanyBookingExceptionStatus.AwaitingBoth ||
            create.ActorId != proposal.CreatedById || create.CommandId is null || create.CommandId == Guid.Empty ||
            !IsUpperHex(create.PayloadHash, 64) ||
            create.CausalAtUtc != proposal.CreatedAtUtc || create.RecordedAtUtc != proposal.CreatedAtUtc ||
            create.ObservedOwnerId != proposal.OwnerIdAtCreation || create.ObservedMembershipId != proposal.MembershipId ||
            create.ObservedCurrentInvitationId != proposal.CurrentInvitationId || create.ObservedRootInvitationId != proposal.RootInvitationId ||
            create.ActedAsProfessional != (create.ActorId == proposal.ProfessionalId) ||
            create.ActedAsOwner != (create.ActorId == proposal.OwnerIdAtCreation) ||
            create.ObservedIdentityReviewId == Guid.Empty)
            throw Inconsistent();
        var creationEvent = SingleProposalEvent(events, "ExcecaoAgenda.Proposta");
        EnsureM2AuditEvent(creationEvent, proposal, create);

        var professionalAccepted = byKind.ContainsKey(CompanyBookingExceptionDecisionKind.AcceptProfessional);
        var companyAccepted = byKind.ContainsKey(CompanyBookingExceptionDecisionKind.AcceptCompany);
        if (professionalAccepted != (proposal.ProfessionalAcceptedAtUtc is not null) ||
            companyAccepted != (proposal.OwnerAcceptedAtUtc is not null)) throw Inconsistent();
        CompanyBookingExceptionDecision? professionalDecision = professionalAccepted
            ? Decision(CompanyBookingExceptionDecisionKind.AcceptProfessional) : null;
        CompanyBookingExceptionDecision? companyDecision = companyAccepted
            ? Decision(CompanyBookingExceptionDecisionKind.AcceptCompany) : null;
        if (professionalDecision is not null)
            ValidateAcceptance(proposal, professionalDecision, true, proposal.ProfessionalAcceptedAtUtc!.Value);
        if (companyDecision is not null)
            ValidateAcceptance(proposal, companyDecision, false, proposal.OwnerAcceptedAtUtc!.Value);

        var acceptedCount = (professionalAccepted ? 1 : 0) + (companyAccepted ? 1 : 0);
        var expectedAwaiting = acceptedCount == 0 ? CompanyBookingExceptionStatus.AwaitingBoth :
            professionalAccepted ? CompanyBookingExceptionStatus.AwaitingOwner :
            companyAccepted ? CompanyBookingExceptionStatus.AwaitingProfessional : CompanyBookingExceptionStatus.Effective;
        CompanyBookingExceptionDecision? finalAcceptance = null;
        if (acceptedCount == 0)
        {
            if (proposal.Status is CompanyBookingExceptionStatus.AwaitingProfessional or CompanyBookingExceptionStatus.AwaitingOwner or
                CompanyBookingExceptionStatus.Effective) throw Inconsistent();
        }
        else if (acceptedCount == 1)
        {
            var single = professionalDecision ?? companyDecision!;
            var expectedTo = professionalAccepted ? CompanyBookingExceptionStatus.AwaitingOwner : CompanyBookingExceptionStatus.AwaitingProfessional;
            if (single.FromStatus != CompanyBookingExceptionStatus.AwaitingBoth || single.ToStatus != expectedTo) throw Inconsistent();
            if (proposal.Status is CompanyBookingExceptionStatus.AwaitingBoth or CompanyBookingExceptionStatus.Effective) throw Inconsistent();
        }
        else
        {
            if (proposal.Status != CompanyBookingExceptionStatus.Effective) throw Inconsistent();
            var professionalFirst = professionalDecision!.ToStatus == CompanyBookingExceptionStatus.AwaitingOwner &&
                professionalDecision.FromStatus == CompanyBookingExceptionStatus.AwaitingBoth &&
                companyDecision!.ToStatus == CompanyBookingExceptionStatus.Effective &&
                companyDecision.FromStatus == CompanyBookingExceptionStatus.AwaitingOwner;
            var companyFirst = companyDecision!.ToStatus == CompanyBookingExceptionStatus.AwaitingProfessional &&
                companyDecision.FromStatus == CompanyBookingExceptionStatus.AwaitingBoth &&
                professionalDecision!.ToStatus == CompanyBookingExceptionStatus.Effective &&
                professionalDecision.FromStatus == CompanyBookingExceptionStatus.AwaitingProfessional;
            if (!professionalFirst && !companyFirst) throw Inconsistent();
            finalAcceptance = professionalFirst ? companyDecision : professionalDecision;
            var firstAt = professionalFirst ? professionalDecision.RecordedAtUtc : companyDecision.RecordedAtUtc;
            if (finalAcceptance.RecordedAtUtc < firstAt) throw Inconsistent();
            expectedAwaiting = finalAcceptance.FromStatus;
        }

        var expectedActionKinds = new HashSet<CompanyBookingExceptionDecisionKind>
        {
            CompanyBookingExceptionDecisionKind.Create
        };
        if (professionalAccepted) expectedActionKinds.Add(CompanyBookingExceptionDecisionKind.AcceptProfessional);
        if (companyAccepted) expectedActionKinds.Add(CompanyBookingExceptionDecisionKind.AcceptCompany);
        var terminalKind = proposal.Status switch
        {
            CompanyBookingExceptionStatus.Effective => CompanyBookingExceptionDecisionKind.Effectivate,
            CompanyBookingExceptionStatus.Declined => CompanyBookingExceptionDecisionKind.Decline,
            CompanyBookingExceptionStatus.Withdrawn => CompanyBookingExceptionDecisionKind.Withdraw,
            CompanyBookingExceptionStatus.Expired => CompanyBookingExceptionDecisionKind.Expire,
            CompanyBookingExceptionStatus.Invalidated => CompanyBookingExceptionDecisionKind.Invalidate,
            _ => (CompanyBookingExceptionDecisionKind?)null
        };
        var terminalKinds = new[] { CompanyBookingExceptionDecisionKind.Effectivate, CompanyBookingExceptionDecisionKind.Decline,
            CompanyBookingExceptionDecisionKind.Withdraw, CompanyBookingExceptionDecisionKind.Expire,
            CompanyBookingExceptionDecisionKind.Invalidate };
        if (terminalKind is null)
        {
            if (proposal.Status != expectedAwaiting || terminalKinds.Any(byKind.ContainsKey) || proposal.TerminalAtUtc is not null ||
                proposal.TerminalCausalAtUtc is not null || proposal.TerminalReason is not null || proposal.BookingId is not null)
                throw Inconsistent();
        }
        else
        {
            var terminal = Decision(terminalKind.Value);
            expectedActionKinds.Add(terminalKind.Value);
            if (terminal.FromStatus != expectedAwaiting || terminal.ToStatus != proposal.Status ||
                terminal.RecordedAtUtc > queriedAt || acceptedCount == 2 && proposal.Status != CompanyBookingExceptionStatus.Effective)
                throw Inconsistent();
            if (proposal.Status == CompanyBookingExceptionStatus.Effective)
            {
                if (proposal.BookingId is null || proposal.TerminalReason is not null ||
                    terminal.ReasonCode is not null ||
                    proposal.TerminalAtUtc != finalAcceptance!.RecordedAtUtc ||
                    proposal.TerminalCausalAtUtc != finalAcceptance.RecordedAtUtc ||
                    terminal.ActorId != finalAcceptance.ActorId || terminal.CommandId is not null || terminal.PayloadHash is not null ||
                    terminal.TriggeredByDecisionId != finalAcceptance.Id ||
                    terminal.CausalAtUtc != finalAcceptance.CausalAtUtc || terminal.RecordedAtUtc != finalAcceptance.RecordedAtUtc ||
                    terminal.FromStatus != finalAcceptance.FromStatus || terminal.ToStatus != CompanyBookingExceptionStatus.Effective ||
                    terminal.ActedAsProfessional != finalAcceptance.ActedAsProfessional || terminal.ActedAsOwner != finalAcceptance.ActedAsOwner ||
                    terminal.ObservedOwnerId != finalAcceptance.ObservedOwnerId || terminal.ObservedMembershipId != finalAcceptance.ObservedMembershipId ||
                    terminal.ObservedCurrentInvitationId != finalAcceptance.ObservedCurrentInvitationId ||
                    terminal.ObservedRootInvitationId != finalAcceptance.ObservedRootInvitationId ||
                    terminal.ObservedIdentityReviewId is not null) throw Inconsistent();
            }
            else
            {
                if (proposal.BookingId is not null || terminal.TriggeredByDecisionId is not null ||
                    proposal.TerminalAtUtc != terminal.RecordedAtUtc || proposal.TerminalCausalAtUtc != terminal.CausalAtUtc)
                    throw Inconsistent();
                if (proposal.Status == CompanyBookingExceptionStatus.Expired)
                {
                    if (terminal.ActorId is not null || terminal.CommandId is not null || terminal.PayloadHash is not null ||
                        terminal.ActedAsProfessional || terminal.ActedAsOwner || terminal.ObservedOwnerId is not null ||
                        terminal.ObservedMembershipId is not null || terminal.ObservedCurrentInvitationId is not null ||
                        terminal.ObservedRootInvitationId is not null || terminal.ObservedIdentityReviewId is not null ||
                        terminal.CausalAtUtc != proposal.StartsAtUtc || terminal.RecordedAtUtc < proposal.StartsAtUtc ||
                        terminal.ReasonCode is not null ||
                        proposal.TerminalCausalAtUtc != proposal.StartsAtUtc || proposal.TerminalAtUtc < proposal.StartsAtUtc ||
                        proposal.TerminalReason is not null) throw Inconsistent();
                }
                else
                {
                    if (terminal.ActorId is not Guid terminalActor ||
                        terminal.CausalAtUtc != terminal.RecordedAtUtc || terminal.RecordedAtUtc >= proposal.StartsAtUtc)
                        throw Inconsistent();
                    if (proposal.Status == CompanyBookingExceptionStatus.Declined)
                    {
                        if (terminal.CommandId is null || terminal.CommandId == Guid.Empty || !IsUpperHex(terminal.PayloadHash, 64) ||
                            proposal.TerminalReason is not null || terminal.ReasonCode is not null ||
                            !(terminal.ActedAsProfessional && proposal.ProfessionalAcceptedAtUtc is null ||
                              terminal.ActedAsOwner && proposal.OwnerAcceptedAtUtc is null)) throw Inconsistent();
                        ValidatePartyObservation(proposal, terminal, terminalActor, allowChangedOwner: false);
                    }
                    else if (proposal.Status == CompanyBookingExceptionStatus.Withdrawn)
                    {
                        if (terminal.CommandId is null || terminal.CommandId == Guid.Empty || !IsUpperHex(terminal.PayloadHash, 64) ||
                            proposal.TerminalReason is not null || terminal.ReasonCode is not null) throw Inconsistent();
                        ValidatePartyObservation(proposal, terminal, terminalActor, allowChangedOwner: false);
                    }
                    else
                    {
                        if (terminal.CommandId is not null || terminal.PayloadHash is not null ||
                            terminal.ReasonCode is null || terminal.ReasonCode != proposal.TerminalReason ||
                            terminal.ReasonCode is not ("PROPRIETARIO_ALTERADO" or "IDENTIDADE_CLIENTE_ALTERADA" or
                                "ACORDO_ALTERADO" or "PROFISSIONAL_INDISPONIVEL" or "SAIDA_APROVADA") ||
                            terminal.ActedAsProfessional != (terminalActor == proposal.ProfessionalId) ||
                            terminal.ObservedOwnerId is not Guid observedOwner ||
                            terminal.ActedAsOwner != (observedOwner == terminalActor) ||
                            !terminal.ActedAsProfessional && !terminal.ActedAsOwner ||
                            terminal.ObservedIdentityReviewId is not null) throw Inconsistent();
                    }
                }
            }
        }

        if (byKind.Keys.Any(kind => !expectedActionKinds.Contains(kind))) throw Inconsistent();
        if (events.Count != expectedActionKinds.Count) throw Inconsistent();
        var projected = new List<(AuditEvent Event, CompanyBookingExceptionDecision Decision)>();
        foreach (var kind in expectedActionKinds)
        {
            var decision = Decision(kind);
            var action = M2DecisionActions[kind];
            var eventRow = SingleProposalEvent(events, action);
            EnsureM2AuditEvent(eventRow, proposal, decision);
            projected.Add((eventRow, decision));
        }
        return new(projected, terminalKind == CompanyBookingExceptionDecisionKind.Effectivate
            ? Decision(CompanyBookingExceptionDecisionKind.Effectivate) : null, finalAcceptance);
    }

    private static void ValidateM2DigestAndDecision(CompanyBookingExceptionProposal proposal,
        CompanyBookingExceptionDecision decision)
    {
        if (decision.ProposalId != proposal.Id || decision.FactsDigest != proposal.FactsDigest ||
            !IsUpperHex(decision.FactsDigest, 64)) throw Inconsistent();
    }

    private static void ValidateAcceptance(CompanyBookingExceptionProposal proposal,
        CompanyBookingExceptionDecision decision, bool professional, DateTime acceptedAt)
    {
        ValidateM2DigestAndDecision(proposal, decision);
        var actor = decision.ActorId;
        var expectedActor = professional ? proposal.ProfessionalId : proposal.OwnerIdAtCreation;
        if (actor != expectedActor || decision.CommandId is null || decision.CommandId == Guid.Empty ||
            !IsUpperHex(decision.PayloadHash, 64) ||
            decision.CausalAtUtc != acceptedAt || decision.RecordedAtUtc != acceptedAt ||
            acceptedAt < proposal.CreatedAtUtc || acceptedAt >= proposal.StartsAtUtc ||
            decision.ObservedOwnerId != proposal.OwnerIdAtCreation || decision.ObservedMembershipId != proposal.MembershipId ||
            decision.ObservedCurrentInvitationId != proposal.CurrentInvitationId ||
            decision.ObservedRootInvitationId != proposal.RootInvitationId || decision.ObservedIdentityReviewId is not null ||
            decision.ActedAsProfessional != (actor == proposal.ProfessionalId) ||
            decision.ActedAsOwner != (actor == proposal.OwnerIdAtCreation) ||
            professional && !decision.ActedAsProfessional || !professional && !decision.ActedAsOwner)
            throw Inconsistent();
        EnsureProposalDecisionEventActor(decision, professional ? CompanyBookingExceptionDecisionKind.AcceptProfessional :
            CompanyBookingExceptionDecisionKind.AcceptCompany);
    }

    private static void EnsureProposalDecisionEventActor(CompanyBookingExceptionDecision decision,
        CompanyBookingExceptionDecisionKind kind)
    {
        if (decision.Kind != kind) throw Inconsistent();
    }

    private static void ValidatePartyObservation(CompanyBookingExceptionProposal proposal,
        CompanyBookingExceptionDecision decision, Guid actor, bool allowChangedOwner)
    {
        if (!decision.ActedAsProfessional && !decision.ActedAsOwner ||
            decision.ActedAsProfessional && actor != proposal.ProfessionalId ||
            decision.ActedAsOwner && (allowChangedOwner ? decision.ObservedOwnerId != actor :
                decision.ObservedOwnerId != proposal.OwnerIdAtCreation || actor != proposal.OwnerIdAtCreation) ||
            decision.ObservedMembershipId is null || decision.ObservedCurrentInvitationId is null ||
            decision.ObservedRootInvitationId != proposal.RootInvitationId || decision.ObservedIdentityReviewId is not null)
            throw Inconsistent();
        ValidateM2DigestAndDecision(proposal, decision);
    }

    private static void EnsureM2AuditEvent(AuditEvent row, CompanyBookingExceptionProposal proposal,
        CompanyBookingExceptionDecision decision)
    {
        if (row.EmpresaId != proposal.CompanyId || row.ResourceId != proposal.Id ||
            row.ActorId != decision.ActorId || row.OccurredAt != decision.CausalAtUtc || row.Reason is not null ||
            row.Action != M2DecisionActions[decision.Kind]) throw Inconsistent();
    }

    private static void EnsureM2BookingEvent(AuditEvent row, CompanyBookingExceptionProposal proposal,
        ContextBooking booking, CompanyBookingExceptionDecision effectuation,
        CompanyBookingExceptionDecision finalAcceptance)
    {
        if (row.EmpresaId != proposal.CompanyId || row.ResourceId != booking.Id ||
            row.ActorId != finalAcceptance.ActorId || row.OccurredAt != effectuation.CausalAtUtc || row.Reason is not null)
            throw Inconsistent();
    }

    private async Task ValidateM2BookingSourceAsync(AppDbContext db, CompanyBookingExceptionProposal proposal,
        ContextBooking booking, CompanyBookingExceptionDecision finalAcceptance,
        CompanyBookingExceptionDecision effectuation, CancellationToken ct)
    {
        var customer = await db.ContextCustomers.AsNoTracking().Where(x => x.Id == booking.CustomerId)
            .Select(x => new { x.CompanyId, x.PersonalOwnerId }).SingleOrDefaultAsync(ct);
        var service = await db.ContextServices.AsNoTracking().Where(x => x.Id == booking.ServiceId)
            .Select(x => new { x.CompanyId, x.PersonalOwnerId }).SingleOrDefaultAsync(ct);
        var space = booking.SpaceId is Guid spaceId
            ? await db.EspacosEmpresa.AsNoTracking().Where(x => x.Id == spaceId)
                .Select(x => new { x.EmpresaId }).SingleOrDefaultAsync(ct)
            : null;
        if (booking.CompanyId != proposal.CompanyId || booking.PersonalOwnerId is not null ||
            booking.CustomerId != proposal.CustomerId || booking.IdentityCustomerId != proposal.IdentityCustomerId ||
            booking.ServiceId != proposal.ServiceId || booking.ServiceName != proposal.ServiceName ||
            booking.DurationMinutes != proposal.DurationMinutes || booking.Price != proposal.Price ||
            booking.CreatedAtUtc != effectuation.CausalAtUtc || booking.CreatedAtUtc != effectuation.RecordedAtUtc ||
            customer?.CompanyId != proposal.CompanyId || customer.PersonalOwnerId is not null ||
            service?.CompanyId != proposal.CompanyId || service.PersonalOwnerId is not null || space?.EmpresaId != proposal.CompanyId)
            throw Inconsistent();
        try
        {
            if (!await db.ContextCustomers.AsNoTracking().AnyAsync(x => x.Id == booking.IdentityCustomerId &&
                    x.CompanyId == proposal.CompanyId && x.PersonalOwnerId == null, ct)) throw Inconsistent();
            var evidence = await BookingFinancialSnapshotService.ReadVerifiedEvidenceAsync(db, booking, ct);
            var snapshot = evidence.Snapshot;
            if (snapshot is null || snapshot.CompanyId != proposal.CompanyId || snapshot.PersonalOwnerId is not null ||
                snapshot.OriginalProfessionalId != proposal.ProfessionalId || snapshot.MembershipId != proposal.MembershipId ||
                snapshot.AgreementInvitationId != proposal.RootInvitationId ||
                snapshot.OriginalServiceDate != proposal.Date || snapshot.CapturedAtUtc != booking.CreatedAtUtc ||
                snapshot.CapturedAtUtc != effectuation.CausalAtUtc || snapshot.CapturedById != finalAcceptance.ActorId ||
                snapshot.State is not (BookingFinancialState.Known or BookingFinancialState.Unknown) ||
                snapshot.PriceCents != checked((long)(proposal.Price * 100m))) throw Inconsistent();
            if (proposal.FinancialTermsState == "Unknown" && snapshot.State == BookingFinancialState.Known)
            {
                if (snapshot.FinancialTermsVersionId is not Guid versionId) throw Inconsistent();
                var version = await db.Set<FinancialTermsVersion>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == versionId, ct);
                if (version is null || version.Status != FinancialTermsStatus.Accepted ||
                    version.MembershipId != proposal.MembershipId || version.AgreementInvitationId != proposal.RootInvitationId ||
                    version.DecidedAtUtc is null || version.DecidedAtUtc < proposal.CreatedAtUtc ||
                    version.DecidedAtUtc > snapshot.CapturedAtUtc || version.EffectiveFrom > proposal.Date ||
                    version.VersionNumber != snapshot.FinancialTermsVersionNumber ||
                    version.EffectiveFrom != snapshot.FinancialTermsEffectiveFrom ||
                    version.RequiresAbsenceApproval != snapshot.RequiresAbsenceApproval ||
                    version.Currency != snapshot.Currency || version.RentCents != snapshot.RentCents ||
                    version.RentPeriod != snapshot.RentPeriod || version.CommissionPercent != snapshot.CommissionPercent ||
                    version.CommissionBasis != snapshot.CommissionBasis || version.SettlementPeriod != snapshot.SettlementPeriod)
                    throw Inconsistent();
            }
            else if (proposal.FinancialTermsState != snapshot.State.ToString()) throw Inconsistent();
        }
        catch (BusinessException error) when (error.Status == 409) { throw Inconsistent(); }
        catch (ArgumentException) { throw Inconsistent(); }
    }

    private static AuditEvent SingleProposalEvent(IReadOnlyCollection<AuditEvent> events, string action)
    {
        var matches = events.Where(x => x.Action == action).Take(2).ToArray();
        if (matches.Length != 1) throw Inconsistent();
        return matches[0];
    }

    private static AuditEvent SingleBookingEvent(IReadOnlyCollection<AuditEvent> events, string action)
    {
        var matches = events.Where(x => x.Action == action).Take(2).ToArray();
        if (matches.Length != 1) throw Inconsistent();
        return matches[0];
    }

    private static ScopedEvent ProjectM2Event(AuditEvent row, Guid actor, string kind) => new()
    {
        Id = row.Id,
        Action = row.Action,
        ResourceId = row.ResourceId!.Value,
        OccurredAt = row.OccurredAt,
        Kind = kind,
        AuthorCategory = row.ActorId == actor ? "titular" : row.ActorId is not null ? "outra pessoa" :
            row.Action == "ExcecaoAgenda.Expirada" ? "sistema" : "não registrado"
    };

    private static void EnsureProposalInterval(CompanyBookingExceptionProposal proposal)
    {
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(proposal.TimeZoneId);
            var start = proposal.Date.ToDateTime(proposal.StartTime, DateTimeKind.Unspecified);
            var end = proposal.Date.ToDateTime(proposal.EndTime, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(start) || zone.IsAmbiguousTime(start) || zone.IsInvalidTime(end) || zone.IsAmbiguousTime(end) ||
                proposal.DurationMinutes != (int)(end - start).TotalMinutes ||
                TimeZoneInfo.ConvertTimeToUtc(start, zone) != proposal.StartsAtUtc ||
                TimeZoneInfo.ConvertTimeToUtc(end, zone) != proposal.EndsAtUtc) throw Inconsistent();
        }
        catch (TimeZoneNotFoundException) { throw Inconsistent(); }
        catch (InvalidTimeZoneException) { throw Inconsistent(); }
        catch (ArgumentException) { throw Inconsistent(); }
    }

    private static bool IsUpperHex(string? value, int length) => value is { Length: var actual } && actual == length &&
        value.All(x => x is >= '0' and <= '9' or >= 'A' and <= 'F');

    private sealed record M2Invitation(Guid Id, Guid CompanyId, Guid InviteeId, PapelVinculo Role,
        InvitationStatus Status, DateTime CreatedAtUtc, DateTime ExpiresAtUtc,
        DateTime? ResolvedAtUtc, Guid? ReplacesInvitationId);

    private sealed record M2DecisionValidation(
        IReadOnlyList<(AuditEvent Event, CompanyBookingExceptionDecision Decision)> ProposalEvents,
        CompanyBookingExceptionDecision? Effectuation, CompanyBookingExceptionDecision? FinalAcceptance);
}
