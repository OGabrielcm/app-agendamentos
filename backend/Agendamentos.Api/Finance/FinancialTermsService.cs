using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json.Serialization;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Finance;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProposeFinancialTermsInput([Required] DateOnly? EffectiveFrom,
    [Required] bool? RequiresAbsenceApproval);
public sealed record FinancialTermsDto(Guid Id, Guid MembershipId, Guid AgreementInvitationId, int VersionNumber,
    DateOnly EffectiveFrom, bool RequiresAbsenceApproval, string Status, DateTime ProposedAtUtc,
    DateTime? DecidedAtUtc, string MonetaryTermsState, bool CanAccept, bool BelongsToCurrentAgreement);
public sealed record FinancialTermsMembershipDto(Guid Id, Guid UserId, string Name,
    string Role, string Status);
public sealed record FinancialTermsNoticeDto(Guid Id, Guid CompanyId, Guid MembershipId,
    Guid VersionId, int VersionNumber, string Kind, DateTime CreatedAtUtc, DateTime? ReadAtUtc);
public sealed record MyFinancialAgreementDto(Guid CompanyId, string CompanyName, Guid MembershipId,
    string Role, string Status, IReadOnlyList<FinancialTermsDto> Versions);

public sealed class FinancialTermsService(AppDbContext db, TimeProvider clock, AgendaClock agendaClock)
{
    public async Task<IReadOnlyList<FinancialTermsMembershipDto>> MembershipsAsync(Guid actor,
        Guid companyId, CancellationToken ct)
    {
        await EnsureActorAsync(actor, ct);
        var company = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == companyId, ct)
            ?? throw BusinessException.NotFound();
        var owner = company.ProprietarioId == actor;
        var members = await db.VinculosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId &&
            (owner || x.UsuarioId == actor) && (x.Papel == PapelVinculo.Profissional &&
                x.Estado == EstadoVinculo.Ativo && x.Usuario.AccessEnabled && !x.Usuario.PendingInvitation ||
                db.Set<FinancialTermsVersion>().Any(v => v.MembershipId == x.Id)))
            .OrderBy(x => x.Usuario.Nome).ThenBy(x => x.Id)
            .Select(x => new FinancialTermsMembershipDto(x.Id, x.UsuarioId, x.Usuario.Nome,
                x.Papel.ToString(), x.Estado.ToString())).ToListAsync(ct);
        if (!owner && members.Count == 0) throw BusinessException.NotFound();
        return members;
    }

    public async Task<IReadOnlyList<FinancialTermsDto>> ListAsync(Guid actor, Guid companyId,
        Guid membershipId, CancellationToken ct)
    {
        var membership = await HistoryMembershipAsync(actor, companyId, membershipId, ct);
        var agreementId = membership.Papel == PapelVinculo.Profissional &&
            membership.Estado == EstadoVinculo.Ativo && membership.Usuario.AccessEnabled &&
            !membership.Usuario.PendingInvitation ? await AgreementRootAsync(membership, ct) : null;
        var versions = await db.Set<FinancialTermsVersion>().AsNoTracking()
            .Where(x => x.MembershipId == membershipId).OrderByDescending(x => x.VersionNumber)
            .ToListAsync(ct);
        return versions.Select(x => Map(x, membership.Estado == EstadoVinculo.Ativo &&
            membership.Usuario.AccessEnabled && !membership.Usuario.PendingInvitation ? agreementId : null)).ToArray();
    }

    public async Task<IReadOnlyList<MyFinancialAgreementDto>> MyAgreementsAsync(Guid actor,
        CancellationToken ct)
    {
        await EnsureActorAsync(actor, ct);
        var memberships = await db.VinculosEmpresa.AsNoTracking().Include(x => x.Empresa)
            .Include(x => x.Usuario).Where(x => x.UsuarioId == actor &&
                db.Set<FinancialTermsVersion>().Any(v => v.MembershipId == x.Id))
            .OrderBy(x => x.Empresa.Nome).ThenBy(x => x.Id).ToListAsync(ct);
        var membershipIds = memberships.Select(x => x.Id).ToArray();
        var versions = await db.Set<FinancialTermsVersion>().AsNoTracking()
            .Where(x => membershipIds.Contains(x.MembershipId)).OrderByDescending(x => x.VersionNumber)
            .ToListAsync(ct);
        var result = new List<MyFinancialAgreementDto>(memberships.Count);
        foreach (var membership in memberships)
        {
            var agreementId = membership.Papel == PapelVinculo.Profissional &&
                membership.Estado == EstadoVinculo.Ativo ? await AgreementRootAsync(membership, ct) : null;
            result.Add(new(membership.EmpresaId, membership.Empresa.Nome, membership.Id,
                membership.Papel.ToString(), membership.Estado.ToString(), versions
                    .Where(x => x.MembershipId == membership.Id).Select(x => Map(x, agreementId)).ToArray()));
        }
        return result;
    }

    public async Task<FinancialTermsDto> EffectiveAsync(Guid actor, Guid companyId,
        Guid membershipId, DateOnly date, CancellationToken ct)
    {
        var membership = await MembershipAsync(actor, companyId, membershipId, ct);
        EnsureProfessionalAvailable(membership);
        var agreementId = await AgreementRootAsync(membership, ct) ?? throw NoEffectiveVersion();
        var version = await db.Set<FinancialTermsVersion>().AsNoTracking().Where(x =>
            x.MembershipId == membershipId && x.AgreementInvitationId == agreementId &&
            x.Status == FinancialTermsStatus.Accepted &&
            x.EffectiveFrom <= date).OrderByDescending(x => x.EffectiveFrom)
            .ThenByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct)
            ?? throw NoEffectiveVersion();
        return Map(version, agreementId);
    }

    public async Task<FinancialTermsDto> ProposeAsync(Guid actor, Guid companyId,
        Guid membershipId, ProposeFinancialTermsInput input, CancellationToken ct)
    {
        if (input.EffectiveFrom is not DateOnly effectiveFrom ||
            input.RequiresAbsenceApproval is not bool requiresApproval) throw BusinessException.Invalid();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var membership = await MembershipAsync(actor, companyId, membershipId, ct);
            if (membership.Empresa.ProprietarioId != actor) throw BusinessException.NotFound();
            EnsureProfessionalAvailable(membership);
            var agreementId = await AgreementRootAsync(membership, ct) ?? throw AgreementChanged();
            EnsureFuture(effectiveFrom);
            if (await db.Set<FinancialTermsVersion>().AnyAsync(x => x.MembershipId == membershipId &&
                x.AgreementInvitationId == agreementId &&
                x.Status == FinancialTermsStatus.Pending, ct))
                throw new BusinessException(409, "TERMOS_PROPOSTA_PENDENTE",
                    "Resolva a proposta de condições atual antes de criar outra.");
            if (await db.Set<FinancialTermsVersion>().AnyAsync(x => x.MembershipId == membershipId &&
                x.AgreementInvitationId == agreementId &&
                x.Status == FinancialTermsStatus.Accepted && x.EffectiveFrom == effectiveFrom, ct))
                throw new BusinessException(409, "TERMOS_VIGENCIA_EXISTENTE",
                    "Já existe uma versão aceita para esta data. Escolha outra vigência.");
            var number = await db.Set<FinancialTermsVersion>().Where(x => x.MembershipId == membershipId)
                .MaxAsync(x => (int?)x.VersionNumber, ct) ?? 0;
            var now = clock.GetUtcNow().UtcDateTime;
            var version = new FinancialTermsVersion
            {
                MembershipId = membershipId,
                AgreementInvitationId = agreementId,
                VersionNumber = number + 1,
                EffectiveFrom = effectiveFrom,
                RequiresAbsenceApproval = requiresApproval,
                ProposedById = actor,
                ProposedAtUtc = now
            };
            db.Set<FinancialTermsVersion>().Add(version);
            AddNotice(version, membership.UsuarioId, FinancialTermsNoticeKind.Proposed, now);
            Audit(actor, companyId, version.Id, "TermosFinanceiros.Propostos", now);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Map(version, agreementId);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
    }

    public Task<FinancialTermsDto> AcceptAsync(Guid actor, Guid companyId, Guid membershipId,
        Guid id, CancellationToken ct) => DecideAsync(actor, companyId, membershipId, id,
            FinancialTermsStatus.Accepted, ct);

    public Task<FinancialTermsDto> DeclineAsync(Guid actor, Guid companyId, Guid membershipId,
        Guid id, CancellationToken ct) => DecideAsync(actor, companyId, membershipId, id,
            FinancialTermsStatus.Declined, ct);

    public Task<FinancialTermsDto> RevokeAsync(Guid actor, Guid companyId, Guid membershipId,
        Guid id, CancellationToken ct) => DecideAsync(actor, companyId, membershipId, id,
            FinancialTermsStatus.Revoked, ct);

    private async Task<FinancialTermsDto> DecideAsync(Guid actor, Guid companyId,
        Guid membershipId, Guid id, FinancialTermsStatus decision, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var membership = decision == FinancialTermsStatus.Accepted
                ? await MembershipAsync(actor, companyId, membershipId, ct)
                : await HistoryMembershipAsync(actor, companyId, membershipId, ct);
            if (decision == FinancialTermsStatus.Revoked
                ? membership.Empresa.ProprietarioId != actor : membership.UsuarioId != actor)
                throw BusinessException.NotFound();
            var version = await db.Set<FinancialTermsVersion>().SingleOrDefaultAsync(x =>
                x.Id == id && x.MembershipId == membershipId, ct) ?? throw BusinessException.NotFound();
            if (version.Status != FinancialTermsStatus.Pending)
                throw new BusinessException(409, "TERMOS_PROPOSTA_ENCERRADA",
                    "A proposta de condições já foi respondida ou revogada.");
            var currentAgreementId = membership.Papel == PapelVinculo.Profissional &&
                membership.Estado == EstadoVinculo.Ativo ? await AgreementRootAsync(membership, ct) : null;
            if (decision == FinancialTermsStatus.Accepted)
            {
                EnsureProfessionalAvailable(membership);
                var agreementId = currentAgreementId ?? throw AgreementChanged();
                if (version.AgreementInvitationId != agreementId) throw AgreementChanged();
                EnsureFuture(version.EffectiveFrom);
                if (await db.Set<FinancialTermsVersion>().AnyAsync(x => x.MembershipId == membershipId &&
                    x.AgreementInvitationId == agreementId &&
                    x.Status == FinancialTermsStatus.Accepted && x.EffectiveFrom == version.EffectiveFrom, ct))
                    throw new BusinessException(409, "TERMOS_VIGENCIA_EXISTENTE",
                        "Já existe uma versão aceita para esta data. Peça uma nova proposta.");
            }
            var now = clock.GetUtcNow().UtcDateTime;
            version.Status = decision;
            version.DecidedById = actor;
            version.DecidedAtUtc = now;
            var (kind, action) = decision switch
            {
                FinancialTermsStatus.Accepted => (FinancialTermsNoticeKind.Accepted, "TermosFinanceiros.Aceitos"),
                FinancialTermsStatus.Declined => (FinancialTermsNoticeKind.Declined, "TermosFinanceiros.Recusados"),
                _ => (FinancialTermsNoticeKind.Revoked, "TermosFinanceiros.Revogados")
            };
            AddNotice(version, decision == FinancialTermsStatus.Revoked ? membership.UsuarioId :
                membership.Empresa.ProprietarioId, kind, now);
            Audit(actor, companyId, id, action, now);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Map(version, currentAgreementId);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
    }

    public async Task<IReadOnlyList<FinancialTermsNoticeDto>> NoticesAsync(Guid actor, CancellationToken ct)
    {
        await EnsureActorAsync(actor, ct);
        return await db.Set<FinancialTermsNotice>().AsNoTracking().Where(x => x.RecipientId == actor)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Select(x => new FinancialTermsNoticeDto(x.Id, x.Version.Membership.EmpresaId,
                x.Version.MembershipId, x.VersionId, x.Version.VersionNumber, x.Kind.ToString(),
                x.CreatedAtUtc, x.ReadAtUtc)).ToListAsync(ct);
    }

    public async Task<FinancialTermsNoticeDto> ReadNoticeAsync(Guid actor, Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await EnsureActorAsync(actor, ct);
            var notice = await db.Set<FinancialTermsNotice>().Include(x => x.Version)
                .ThenInclude(x => x.Membership).SingleOrDefaultAsync(x => x.Id == id && x.RecipientId == actor, ct)
                ?? throw BusinessException.NotFound();
            var now = clock.GetUtcNow().UtcDateTime;
            notice.ReadAtUtc ??= new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new(notice.Id, notice.Version.Membership.EmpresaId, notice.Version.MembershipId,
                notice.VersionId, notice.Version.VersionNumber, notice.Kind.ToString(),
                notice.CreatedAtUtc, notice.ReadAtUtc);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
    }

    private async Task<VinculoEmpresa> MembershipAsync(Guid actor, Guid companyId,
        Guid membershipId, CancellationToken ct)
    {
        await EnsureActorAsync(actor, ct);
        var membership = await db.VinculosEmpresa.Include(x => x.Empresa).Include(x => x.Usuario)
            .SingleOrDefaultAsync(x => x.Id == membershipId && x.EmpresaId == companyId, ct)
            ?? throw BusinessException.NotFound();
        if (membership.Papel != PapelVinculo.Profissional ||
            membership.Empresa.ProprietarioId != actor && (membership.UsuarioId != actor ||
                membership.Estado != EstadoVinculo.Ativo)) throw BusinessException.NotFound();
        return membership;
    }

    private async Task<VinculoEmpresa> HistoryMembershipAsync(Guid actor, Guid companyId,
        Guid membershipId, CancellationToken ct)
    {
        await EnsureActorAsync(actor, ct);
        var membership = await db.VinculosEmpresa.Include(x => x.Empresa).Include(x => x.Usuario)
            .SingleOrDefaultAsync(x => x.Id == membershipId && x.EmpresaId == companyId, ct)
            ?? throw BusinessException.NotFound();
        if (membership.Empresa.ProprietarioId != actor && membership.UsuarioId != actor ||
            membership.Papel != PapelVinculo.Profissional && !await db.Set<FinancialTermsVersion>()
                .AnyAsync(x => x.MembershipId == membershipId, ct)) throw BusinessException.NotFound();
        return membership;
    }

    private async Task EnsureActorAsync(Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && x.AccessEnabled &&
            !x.PendingInvitation, ct)) throw BusinessException.NotFound();
    }

    private static void EnsureProfessionalAvailable(VinculoEmpresa membership)
    {
        if (membership.Estado != EstadoVinculo.Ativo || !membership.Usuario.AccessEnabled ||
            membership.Usuario.PendingInvitation)
            throw new BusinessException(409, "TERMOS_VINCULO_INATIVO",
                "A proposta exige um vínculo profissional ativo.");
    }

    private void EnsureFuture(DateOnly effectiveFrom)
    {
        if (effectiveFrom <= DateOnly.FromDateTime(agendaClock.LocalNow))
            throw new BusinessException(409, "TERMOS_VIGENCIA_PASSADA",
                "A vigência precisa começar em uma data futura. Peça uma nova proposta.");
    }

    private FinancialTermsDto Map(FinancialTermsVersion version, Guid? agreementId) => new(version.Id,
        version.MembershipId, version.AgreementInvitationId, version.VersionNumber, version.EffectiveFrom,
        version.RequiresAbsenceApproval, version.Status.ToString(), version.ProposedAtUtc,
        version.DecidedAtUtc, "PendingDecision", version.AgreementInvitationId == agreementId &&
            version.Status == FinancialTermsStatus.Pending &&
            version.EffectiveFrom > DateOnly.FromDateTime(agendaClock.LocalNow),
        version.AgreementInvitationId == agreementId);

    private async Task<Guid?> AgreementRootAsync(VinculoEmpresa membership, CancellationToken ct)
    {
        if (membership.AcceptedInvitationId is not Guid invitationId) return null;
        var visited = new HashSet<Guid>();
        for (var depth = 0; depth < 128; depth++)
        {
            if (!visited.Add(invitationId)) throw AgreementChanged();
            var invitation = await db.CompanyInvitations.AsNoTracking().SingleOrDefaultAsync(x =>
                x.Id == invitationId && x.CompanyId == membership.EmpresaId &&
                x.InviteeId == membership.UsuarioId && x.Role == PapelVinculo.Profissional, ct)
                ?? throw AgreementChanged();
            if (depth == 0 ? invitation.Status != InvitationStatus.Accepted :
                invitation.Status is not (InvitationStatus.Accepted or InvitationStatus.Superseded))
                throw AgreementChanged();
            if (invitation.ReplacesInvitationId is not Guid previousId) return invitation.Id;
            invitationId = previousId;
        }
        throw AgreementChanged();
    }

    private void AddNotice(FinancialTermsVersion version, Guid recipient,
        FinancialTermsNoticeKind kind, DateTime now) => db.Set<FinancialTermsNotice>().Add(new()
        {
            VersionId = version.Id,
            Version = version,
            RecipientId = recipient,
            Kind = kind,
            CreatedAtUtc = now
        });

    private void Audit(Guid actor, Guid companyId, Guid id, string action, DateTime now) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = companyId,
            ResourceId = id,
            Action = action,
            OccurredAt = now
        });

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException) return true;
            if (current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or
                PostgresErrorCodes.UniqueViolation) return true;
        }
        return false;
    }

    private static BusinessException RetryConflict() => new(409, "TERMOS_CONCORRENCIA_REPETIR",
        "As condições ou o vínculo mudaram ao mesmo tempo. Consulte antes de tentar novamente.");

    private static BusinessException AgreementChanged() => new(409, "TERMOS_ACORDO_ALTERADO",
        "O acordo profissional mudou ou está indisponível. Consulte antes de propor ou aceitar condições.");

    private static BusinessException NoEffectiveVersion() => new(404, "TERMOS_SEM_VERSAO_VIGENTE",
        "Não há condição aceita neste acordo para a data consultada.");
}
