using System.Data;
using System.Globalization;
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

public sealed partial class CompanyBookingExceptionProposalService(IDbContextFactory<AppDbContext> contexts,
    TimeProvider clock, AgendaClock agendaClock)
{
    public async Task<CompanyBookingExceptionProposalDto> CreateAsync(PersonalExportCredential credential,
        Guid companyId, CreateCompanyBookingExceptionProposalInput input, CancellationToken ct)
    {
        Validate(companyId, input);
        var payloadHash = CreatePayload(companyId, input);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await LockCredentialAsync(db, credential, ct);
            await credential.VerifyAsync(db, clock, ct);
            var replay = await OwnCommandAsync(db, credential.Actor, input.CommandId!.Value, ct);
            if (replay is not null)
            {
                var result = await ReplayAsync(db, credential, replay, companyId, payloadHash, ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            var reader = new CompanyBookingExceptionPreviewService.Reader(db, contexts, clock, agendaClock);
            var preview = await reader.PreviewAsync(credential.Actor, companyId, new(input.ProfessionalId,
                input.SpaceId, input.ServiceId, input.Date, input.StartTime), ct);
            var customer = await CustomerAsync(db, credential.Actor, companyId, input.CustomerId!.Value, ct);
            if (!preview.CanPrepareException || !string.Equals(preview.PreviewDigest, input.PreviewDigest, StringComparison.Ordinal))
                throw Conflict("PREVIA_EXCECAO_DESATUALIZADA");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Empresas\" WHERE \"Id\" = {companyId} FOR SHARE", ct);
            var owner = await db.Empresas.Where(x => x.Id == companyId).Select(x => x.ProprietarioId).SingleAsync(ct);
            var slot = BookingSlotValidator.Validate(preview.Date, preview.StartTime, preview.DurationMinutes, agendaClock);
            var now = CompanyBookingExceptionDigests.PersistedInstant(clock.GetUtcNow().UtcDateTime);
            if (now >= slot.StartsAtUtc) throw BusinessException.Invalid();
            var proposal = new CompanyBookingExceptionProposal
            {
                CompanyId = companyId,
                ProfessionalId = preview.ProfessionalId,
                MembershipId = preview.Agreement.MembershipId,
                CurrentInvitationId = preview.Agreement.CurrentInvitationId,
                RootInvitationId = preview.Agreement.RootInvitationId,
                OwnerIdAtCreation = owner,
                CustomerId = customer.Id,
                IdentityCustomerId = customer.Id,
                SpaceId = preview.SpaceId,
                ServiceId = preview.ServiceId,
                ServiceName = preview.ServiceName,
                DurationMinutes = preview.DurationMinutes,
                Price = preview.Price,
                Date = preview.Date,
                StartTime = preview.StartTime,
                EndTime = preview.EndTime,
                TimeZoneId = preview.TimeZoneId,
                StartsAtUtc = CompanyBookingExceptionDigests.PersistedInstant(slot.StartsAtUtc),
                EndsAtUtc = CompanyBookingExceptionDigests.PersistedInstant(slot.EndsAtUtc),
                FinancialTermsState = preview.FinancialTermsState,
                ConfirmSimultaneous = input.ConfirmSimultaneous!.Value,
                PreviewDigest = preview.PreviewDigest,
                FactsDigest = string.Empty,
                CreatedById = credential.Actor,
                CreatedAtUtc = now
            };
            proposal.FactsDigest = CompanyBookingExceptionDigests.Facts(proposal);
            var observedReview = await db.CustomerIdentityMergeMembers.Where(x => x.CustomerId == customer.Id)
                .Select(x => (Guid?)x.ReviewId).SingleOrDefaultAsync(ct);
            db.CompanyBookingExceptionProposals.Add(proposal);
            db.CompanyBookingExceptionDecisions.Add(new CompanyBookingExceptionDecision
            {
                ProposalId = proposal.Id,
                Kind = CompanyBookingExceptionDecisionKind.Create,
                ActorId = credential.Actor,
                CommandId = input.CommandId,
                PayloadHash = payloadHash,
                FactsDigest = proposal.FactsDigest,
                ActedAsProfessional = credential.Actor == proposal.ProfessionalId,
                ActedAsOwner = credential.Actor == owner,
                ObservedOwnerId = owner,
                ObservedMembershipId = proposal.MembershipId,
                ObservedCurrentInvitationId = proposal.CurrentInvitationId,
                ObservedRootInvitationId = proposal.RootInvitationId,
                ObservedIdentityReviewId = observedReview,
                FromStatus = CompanyBookingExceptionStatus.AwaitingBoth,
                ToStatus = CompanyBookingExceptionStatus.AwaitingBoth,
                CausalAtUtc = now,
                RecordedAtUtc = now
            });
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                EmpresaId = companyId,
                Action = "ExcecaoAgenda.Proposta",
                ResourceId = proposal.Id,
                OccurredAt = now
            });
            await using (var fresh = await contexts.CreateDbContextAsync(ct))
                await credential.VerifyAsync(fresh, clock, ct);
            await db.SaveChangesAsync(ct);
            await db.Entry(proposal).ReloadAsync(ct);
            var dto = await MapAsync(db, credential.Actor, proposal, ct);
            await transaction.CommitAsync(ct);
            return dto;
        }
        catch (Exception error) when (Concurrent(error))
        {
            await transaction.RollbackAsync(ct);
            await using var reconcile = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(reconcile, clock, ct);
            var applied = await OwnCommandAsync(reconcile, credential.Actor, input.CommandId!.Value, ct);
            if (applied is not null) return await ReplayAsync(reconcile, credential, applied, companyId, payloadHash, ct);
            throw Conflict(HasSqlState(error, PostgresErrorCodes.ExclusionViolation)
                ? "M2_HORARIO_INDISPONIVEL" : "M2_CONCORRENCIA_REVALIDAR");
        }
    }

    public async Task<CompanyBookingExceptionProposalDto> DetailAsync(PersonalExportCredential credential,
        Guid companyId, Guid proposalId, CancellationToken ct)
    {
        CompanyBookingExceptionProposalDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var proposal = await VisibleProposalAsync(db, credential.Actor, companyId, proposalId, ct);
            result = await MapAsync(db, credential.Actor, proposal, ct);
            await transaction.CommitAsync(ct);
        }
        await using var fresh = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(fresh, clock, ct);
        await VisibleProposalAsync(fresh, credential.Actor, companyId, proposalId, ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    public async Task<CompanyBookingExceptionCommandDto> CommandAsync(PersonalExportCredential credential,
        Guid companyId, Guid commandId, CancellationToken ct)
    {
        if (companyId == Guid.Empty || commandId == Guid.Empty) throw BusinessException.Invalid();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
        var applied = await OwnCommandAsync(db, credential.Actor, commandId, ct);
        if (applied is not null)
        {
            var proposal = await db.CompanyBookingExceptionProposals.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == applied.ProposalId && x.CompanyId == companyId, ct);
            if (proposal is null || !await VisibleAsync(db, credential.Actor, proposal, ct)) applied = null;
        }
        await using var fresh = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(fresh, clock, ct);
        if (applied is not null)
        {
            var proposal = await fresh.CompanyBookingExceptionProposals.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == applied.ProposalId && x.CompanyId == companyId, ct);
            if (proposal is null || !await VisibleAsync(fresh, credential.Actor, proposal, ct)) applied = null;
        }
        ct.ThrowIfCancellationRequested();
        return new(commandId, applied is null ? "NotFound" : "Applied", applied?.Kind.ToString(), applied?.ProposalId);
    }

    private async Task<CompanyBookingExceptionProposalDto> ReplayAsync(AppDbContext db, PersonalExportCredential credential,
        CompanyBookingExceptionDecision command, Guid companyId, string payloadHash, CancellationToken ct)
    {
        var proposal = await db.CompanyBookingExceptionProposals.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == command.ProposalId, ct) ?? throw BusinessException.NotFound();
        if (!await VisibleAsync(db, credential.Actor, proposal, ct)) throw BusinessException.NotFound();
        if (proposal.CompanyId != companyId || !string.Equals(command.PayloadHash, payloadHash, StringComparison.Ordinal))
            throw Conflict("M2_COMANDO_DIVERGENTE");
        await using var fresh = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(fresh, clock, ct);
        await VisibleProposalAsync(fresh, credential.Actor, proposal.CompanyId, command.ProposalId, ct);
        return await MapAsync(db, credential.Actor, proposal, ct);
    }

    private async Task<CompanyBookingExceptionProposalDto> MapAsync(AppDbContext db, Guid actor,
        CompanyBookingExceptionProposal p, CancellationToken ct)
    {
        if (p.FactsDigest != CompanyBookingExceptionDigests.Facts(p)) throw Conflict("M2_FATOS_DIVERGENTES");
        var reason = p.Status == CompanyBookingExceptionStatus.Invalidated ? p.TerminalReason
            : p.Status == CompanyBookingExceptionStatus.Expired ? "EXPIRADA" : await EffectiveReasonAsync(db, p, ct);
        var effective = reason == "EXPIRADA" ? CompanyBookingExceptionStatus.Expired
            : reason is not null ? CompanyBookingExceptionStatus.Invalidated : p.Status;
        var owner = await db.Empresas.Where(x => x.Id == p.CompanyId).Select(x => x.ProprietarioId).SingleAsync(ct);
        var actions = new List<string>();
        if (Pending(effective))
        {
            var professional = actor == p.ProfessionalId && await db.VinculosEmpresa.AnyAsync(x =>
                x.Id == p.MembershipId && x.EmpresaId == p.CompanyId && x.UsuarioId == actor &&
                x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct);
            if (professional && p.ProfessionalAcceptedAtUtc is null) actions.Add("AcceptProfessional");
            if (actor == owner && p.OwnerAcceptedAtUtc is null) actions.Add("AcceptCompany");
            if (professional || actor == owner)
            {
                if (professional && p.ProfessionalAcceptedAtUtc is null || actor == owner && p.OwnerAcceptedAtUtc is null)
                    actions.Add("Decline");
                actions.Add("Withdraw");
            }
        }
        return new(p.ContractVersion, p.Id, p.CompanyId, p.Status.ToString(), effective.ToString(), reason,
            p.ProfessionalId, await db.Users.Where(x => x.Id == p.ProfessionalId).Select(x => x.Nome).SingleAsync(ct),
            p.MembershipId, p.CurrentInvitationId, p.RootInvitationId, p.SpaceId,
            await db.EspacosEmpresa.Where(x => x.Id == p.SpaceId && x.EmpresaId == p.CompanyId).Select(x => x.Nome).SingleAsync(ct),
            p.ServiceId, p.ServiceName, p.DurationMinutes, p.Price, p.ConfirmSimultaneous, p.CustomerId, p.IdentityCustomerId,
            await db.ContextCustomers.Where(x => x.Id == p.CustomerId && x.CompanyId == p.CompanyId).Select(x => x.Name).SingleAsync(ct),
            p.Date, p.StartTime, p.EndTime, p.TimeZoneId, p.StartsAtUtc, p.EndsAtUtc, p.ExpiresAtUtc, p.FinancialTermsState,
            p.FactsDigest, new(p.ProfessionalAcceptedAtUtc is not null, p.ProfessionalAcceptedAtUtc),
            new(p.OwnerAcceptedAtUtc is not null, p.OwnerAcceptedAtUtc), p.CreatedById == actor, p.CreatedAtUtc,
            p.TerminalAtUtc, p.BookingId, actions, false);
    }

    private async Task<string?> EffectiveReasonAsync(AppDbContext db, CompanyBookingExceptionProposal p, CancellationToken ct)
    {
        if (!Pending(p.Status)) return null;
        if (clock.GetUtcNow().UtcDateTime >= p.StartsAtUtc) return "EXPIRADA";
        if (!await db.Empresas.AnyAsync(x => x.Id == p.CompanyId && x.ProprietarioId == p.OwnerIdAtCreation, ct))
            return "PROPRIETARIO_ALTERADO";
        var creation = await db.CompanyBookingExceptionDecisions.AsNoTracking()
            .SingleAsync(x => x.ProposalId == p.Id && x.Kind == CompanyBookingExceptionDecisionKind.Create, ct);
        var identityReview = await db.CustomerIdentityMergeMembers.Where(x => x.CustomerId == p.CustomerId)
            .Select(x => (Guid?)x.ReviewId).SingleOrDefaultAsync(ct);
        if (p.IdentityCustomerId != p.CustomerId || identityReview != creation.ObservedIdentityReviewId)
            return "IDENTIDADE_CLIENTE_ALTERADA";
        var membership = await db.VinculosEmpresa.AsNoTracking().Include(x => x.Usuario)
            .SingleOrDefaultAsync(x => x.EmpresaId == p.CompanyId && x.UsuarioId == p.ProfessionalId, ct);
        if (membership is null || membership.Estado != EstadoVinculo.Ativo || membership.Papel != PapelVinculo.Profissional ||
            !membership.Usuario.AccessEnabled || membership.Usuario.PendingInvitation) return "PROFISSIONAL_INDISPONIVEL";
        if (membership.Id != p.MembershipId || membership.AcceptedInvitationId != p.CurrentInvitationId) return "ACORDO_ALTERADO";
        try
        {
            var terms = new FinancialTermsService(db, clock, agendaClock, contexts);
            if ((await terms.ResolveForBookingAsync(membership, p.Date, ct)).AgreementInvitationId != p.RootInvitationId)
                return "ACORDO_ALTERADO";
        }
        catch (BusinessException error) when (error.Status == 409) { return "ACORDO_ALTERADO"; }
        var exit = await new MembershipExitPolicy(db).ApprovedExitDateAsync(p.CompanyId, p.ProfessionalId, ct);
        return exit is not null && p.Date >= exit ? "SAIDA_APROVADA" : null;
    }

    private async Task<ContextCustomer> CustomerAsync(AppDbContext db, Guid actor, Guid companyId, Guid id, CancellationToken ct)
    {
        var requested = await db.ContextCustomers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, ct)
            ?? throw BusinessException.NotFound();
        var resolved = await CustomerIdentityResolver.ResolveAsync(db, requested.Id, null, companyId, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ClientesContextuais\" WHERE \"Id\" = {resolved} FOR SHARE", ct);
        var customer = await db.ContextCustomers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == resolved && x.CompanyId == companyId, ct)
            ?? throw BusinessException.NotFound();
        if (!customer.Active) throw Conflict("CADASTRO_INATIVO");
        if (!await new CompanyService(db, clock).HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct) &&
            customer.RegisteredById != actor && !await db.ContextBookings.AnyAsync(x => x.CompanyId == companyId &&
                x.IdentityCustomerId == resolved && x.ProfessionalId == actor, ct)) throw BusinessException.NotFound();
        return customer;
    }

    private async Task<bool> VisibleAsync(AppDbContext db, Guid actor, CompanyBookingExceptionProposal proposal, CancellationToken ct) =>
        await new CompanyService(db, clock).HasPermissionAsync(actor, proposal.CompanyId, FuncoesEmpresa.AgendaGerir, ct) ||
        actor == proposal.ProfessionalId && await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == proposal.CompanyId &&
            x.UsuarioId == actor && x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct);

    private async Task<CompanyBookingExceptionProposal> VisibleProposalAsync(AppDbContext db, Guid actor,
        Guid companyId, Guid proposalId, CancellationToken ct)
    {
        var proposal = await db.CompanyBookingExceptionProposals.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == proposalId && x.CompanyId == companyId, ct) ?? throw BusinessException.NotFound();
        if (!await VisibleAsync(db, actor, proposal, ct)) throw BusinessException.NotFound();
        return proposal;
    }

    private static Task<CompanyBookingExceptionDecision?> OwnCommandAsync(AppDbContext db, Guid actor, Guid commandId,
        CancellationToken ct) => db.CompanyBookingExceptionDecisions.AsNoTracking()
        .SingleOrDefaultAsync(x => x.ActorId == actor && x.CommandId == commandId, ct);

    private static async Task LockCredentialAsync(AppDbContext db, PersonalExportCredential credential, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {credential.Actor} FOR SHARE", ct);
        if (credential.SessionId is Guid session)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"BrowserSessions\" WHERE \"Id\" = {session} FOR SHARE", ct);
    }

    private static void Validate(Guid companyId, CreateCompanyBookingExceptionProposalInput input)
    {
        if (companyId == Guid.Empty || input.CommandId is null || input.CommandId == Guid.Empty ||
            input.CustomerId is null || input.CustomerId == Guid.Empty || input.ProfessionalId is null || input.ProfessionalId == Guid.Empty ||
            input.SpaceId is null || input.SpaceId == Guid.Empty || input.ServiceId is null || input.ServiceId == Guid.Empty ||
            input.Date is null || input.StartTime is null || input.StartTime.Value.Ticks % TimeSpan.TicksPerMinute != 0 ||
            input.ConfirmSimultaneous is null || input.PreviewDigest is not { Length: 64 } ||
            input.PreviewDigest.Any(x => !char.IsAsciiHexDigit(x))) throw BusinessException.Invalid();
    }

    private static string CreatePayload(Guid companyId, CreateCompanyBookingExceptionProposalInput input) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = "m2-command-v1",
            kind = "Create",
            companyId = companyId.ToString("N"),
            proposalId = "-",
            customerId = input.CustomerId!.Value.ToString("N"),
            professionalId = input.ProfessionalId!.Value.ToString("N"),
            spaceId = input.SpaceId!.Value.ToString("N"),
            serviceId = input.ServiceId!.Value.ToString("N"),
            date = input.Date!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            startTime = input.StartTime!.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
            previewDigest = input.PreviewDigest,
            confirmSimultaneous = input.ConfirmSimultaneous!.Value
        })));

    private static bool Pending(CompanyBookingExceptionStatus status) => status is CompanyBookingExceptionStatus.AwaitingBoth
        or CompanyBookingExceptionStatus.AwaitingOwner or CompanyBookingExceptionStatus.AwaitingProfessional;

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is DbUpdateConcurrencyException || current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or
                PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation) return true;
        return false;
    }

    private static bool HasSqlState(Exception error, string state)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres && postgres.SqlState == state) return true;
        return false;
    }

    private static BusinessException Conflict(string code) => new(409, code, "A proposta precisa ser consultada novamente antes de continuar.");
}
