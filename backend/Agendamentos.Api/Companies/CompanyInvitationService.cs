using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json.Serialization;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Companies;

public sealed record ProposedPeriodInput(Guid SpaceId, int DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt);
public sealed record CreateCompanyInvitationInput([Required, EmailAddress] string Email,
    [Required] PapelVinculo? Role, [Required] IReadOnlyList<ProposedPeriodInput> Periods);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OwnProfessionalProposalInput([Required] IReadOnlyList<ProposedPeriodInput> Periods);
public sealed record ContractedPeriodDto(Guid SpaceId, int DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt, string SpaceName);
public sealed record CompanyInvitationDto(Guid Id, Guid CompanyId, string CompanyName, Guid InviteeId,
    string InviteeName, string Email, string Role, string Status, DateTime ExpiresAtUtc,
    IReadOnlyList<ContractedPeriodDto> Periods, bool InviteeNeedsAccount = false);

public sealed class CompanyInvitationService(AppDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<CompanyInvitationDto>> ForCompanyAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        await Owner(actor, companyId, ct);
        var invitations = await db.CompanyInvitations.AsNoTracking()
            .Include(x => x.Company).Include(x => x.Invitee).Include(x => x.Periods).ThenInclude(x => x.Space)
            .Where(x => x.CompanyId == companyId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        return invitations.Select(Map).ToArray();
    }

    public async Task<IReadOnlyList<CompanyInvitationDto>> MineAsync(Guid actor, CancellationToken ct)
    {
        var invitations = await db.CompanyInvitations.AsNoTracking()
            .Include(x => x.Company).Include(x => x.Invitee).Include(x => x.Periods).ThenInclude(x => x.Space)
            .Where(x => x.InviteeId == actor).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        return invitations.Select(Map).ToArray();
    }

    public async Task<CompanyInvitationDto> CreateAsync(Guid actor, Guid companyId,
        CreateCompanyInvitationInput input, CancellationToken ct)
    {
        var email = InputText.Required(input.Email, 256);
        if (!new EmailAddressAttribute().IsValid(email) || input.Role is not { } role || !Enum.IsDefined(role))
            throw BusinessException.Invalid();
        return await CreateForInviteeAsync(actor, companyId, role, input.Periods, email, false, ct);
    }

    public Task<CompanyInvitationDto> ProposeOwnProfessionalAsync(Guid actor, Guid companyId,
        OwnProfessionalProposalInput input, CancellationToken ct) =>
        CreateForInviteeAsync(actor, companyId, PapelVinculo.Profissional, input.Periods, null, true, ct);

    private async Task<CompanyInvitationDto> CreateForInviteeAsync(Guid actor, Guid companyId,
        PapelVinculo role, IReadOnlyList<ProposedPeriodInput> periods, string? email, bool ownProposal, CancellationToken ct)
    {
        ValidatePeriods(role, periods);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var company = await Owner(actor, companyId, ct);
            var invitee = ownProposal
                ? await db.Users.SingleOrDefaultAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct)
                : await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == email!.ToUpperInvariant() &&
                    x.AccessEnabled && !x.PendingInvitation, ct);
            if (invitee is null) throw BusinessException.NotFound();
            if (!ownProposal && invitee.Id == actor) throw BusinessException.Invalid();
            var result = await CreateCoreAsync(actor, company, invitee, role, periods, ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
    }

    internal static void ValidatePeriods(PapelVinculo role, IReadOnlyList<ProposedPeriodInput>? periods)
    {
        if (!Enum.IsDefined(role) || periods is null ||
            (role == PapelVinculo.Profissional && periods.Count is < 1 or > 70) ||
            (role == PapelVinculo.Atendente && periods.Count != 0) ||
            periods.Any(x => x is null || x.DayOfWeek is < 0 or > 6 || x.StartsAt >= x.EndsAt ||
                x.StartsAt.Ticks % TimeSpan.TicksPerMinute != 0 || x.EndsAt.Ticks % TimeSpan.TicksPerMinute != 0))
            throw BusinessException.Invalid();
    }

    internal async Task<CompanyInvitationDto> CreateForPendingAccountInTransactionAsync(Guid actor,
        Guid companyId, Usuario invitee, PapelVinculo role, IReadOnlyList<ProposedPeriodInput> periods, CancellationToken ct)
    {
        ValidatePeriods(role, periods);
        if (!invitee.PendingInvitation || !invitee.AccessEnabled) throw BusinessException.Invalid();
        var company = await Owner(actor, companyId, ct);
        return await CreateCoreAsync(actor, company, invitee, role, periods, ct);
    }

    internal async Task RevalidateRenewalAsync(CompanyInvitation invitation, DateTime now, CancellationToken ct)
    {
        var periods = invitation.Periods.Select(x => new ProposedPeriodInput(x.SpaceId,
            x.DayOfWeek, x.StartsAt, x.EndsAt)).ToArray();
        ValidatePeriods(invitation.Role, periods);
        var spaceIds = periods.Select(x => x.SpaceId).Distinct().ToArray();
        var activeSpaces = await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == invitation.CompanyId &&
            x.Ativo && spaceIds.Contains(x.Id), ct);
        if (activeSpaces != spaceIds.Length)
            throw new BusinessException(409, "ESPACO_INATIVO", "Um dos espaços do convite não está mais ativo.");
        EnsureNoInternalOverlap(periods);
        await EnsurePeriodsAvailable(periods, invitation.InviteeId, now, ct, invitation.Id);
    }

    private async Task<CompanyInvitationDto> CreateCoreAsync(Guid actor, Empresa company, Usuario invitee,
        PapelVinculo role, IReadOnlyList<ProposedPeriodInput> periods, CancellationToken ct)
    {
        var companyId = company.Id;
        var now = clock.GetUtcNow().UtcDateTime;
        if (await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId && x.UsuarioId == invitee.Id &&
            x.Estado != EstadoVinculo.Encerrado, ct) ||
            await db.CompanyInvitations.AnyAsync(x => x.CompanyId == companyId && x.InviteeId == invitee.Id &&
                x.Status == InvitationStatus.Pending && x.ExpiresAtUtc > now, ct))
            throw new BusinessException(409, "VINCULO_EXISTENTE", "Já existe vínculo ou convite vigente para esta pessoa.");

        var spaceIds = periods.Select(x => x.SpaceId).Distinct().ToArray();
        var spaces = await db.EspacosEmpresa.Where(x => x.EmpresaId == companyId && x.Ativo &&
            spaceIds.Contains(x.Id)).ToArrayAsync(ct);
        if (spaces.Length != spaceIds.Length) throw BusinessException.NotFound();
        EnsureNoInternalOverlap(periods);
        await EnsurePeriodsAvailable(periods, invitee.Id, now, ct);

        var invitation = new CompanyInvitation
        {
            CompanyId = companyId,
            Company = company,
            InviteeId = invitee.Id,
            Invitee = invitee,
            Role = role,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(7),
            Periods = periods.Select(x => new ContractedPeriod
            {
                SpaceId = x.SpaceId,
                Space = spaces.Single(space => space.Id == x.SpaceId),
                DayOfWeek = x.DayOfWeek,
                StartsAt = x.StartsAt,
                EndsAt = x.EndsAt
            }).ToList()
        };
        db.CompanyInvitations.Add(invitation);
        Audit(actor, companyId, "ConviteEmpresa.Criado", invitation.Id, now);
        await db.SaveChangesAsync(ct);
        return Map(invitation);
    }

    public Task<CompanyInvitationDto> AcceptAsync(Guid actor, Guid id, CancellationToken ct) =>
        ResolveAsync(actor, id, InvitationStatus.Accepted, ct);

    public Task<CompanyInvitationDto> DeclineAsync(Guid actor, Guid id, CancellationToken ct) =>
        ResolveAsync(actor, id, InvitationStatus.Declined, ct);

    public Task<CompanyInvitationDto> RevokeAsync(Guid actor, Guid id, CancellationToken ct) =>
        ResolveAsync(actor, id, InvitationStatus.Revoked, ct);

    private async Task<CompanyInvitationDto> ResolveAsync(Guid actor, Guid id, InvitationStatus decision, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var invitation = await db.CompanyInvitations.Include(x => x.Company).Include(x => x.Invitee)
                .Include(x => x.Periods).ThenInclude(x => x.Space).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw BusinessException.NotFound();
            if (decision == InvitationStatus.Revoked ? invitation.Company.ProprietarioId != actor : invitation.InviteeId != actor)
                throw BusinessException.NotFound();
            var now = clock.GetUtcNow().UtcDateTime;
            if (invitation.Status != InvitationStatus.Pending || invitation.ExpiresAtUtc <= now)
                throw new BusinessException(409, "CONVITE_ENCERRADO", "O convite não está mais vigente.");
            if (decision == InvitationStatus.Accepted)
            {
                if (!invitation.Invitee.AccessEnabled || invitation.Invitee.PendingInvitation)
                    throw BusinessException.Forbidden();
                var previousMembership = await db.VinculosEmpresa.SingleOrDefaultAsync(x =>
                    x.EmpresaId == invitation.CompanyId && x.UsuarioId == actor, ct);
                if (previousMembership is not null && previousMembership.Estado != EstadoVinculo.Encerrado)
                    throw new BusinessException(409, "VINCULO_EXISTENTE", "Já existe vínculo ativo para esta empresa.");
                if (invitation.Role == PapelVinculo.Profissional)
                {
                    var proposed = invitation.Periods.Select(x => new ProposedPeriodInput(x.SpaceId,
                        x.DayOfWeek, x.StartsAt, x.EndsAt)).ToArray();
                    var spaceIds = proposed.Select(x => x.SpaceId).Distinct().ToArray();
                    var activeSpaces = await db.EspacosEmpresa.Where(x => x.EmpresaId == invitation.CompanyId && x.Ativo &&
                        spaceIds.Contains(x.Id)).CountAsync(ct);
                    if (activeSpaces != spaceIds.Length)
                        throw new BusinessException(409, "ESPACO_INATIVO", "Um dos espaços do convite não está mais ativo.");
                    await EnsurePeriodsAvailable(proposed, actor, now, ct, id);
                    await EnsureNoBookedConflicts(actor, proposed, now, ct);
                }
                if (previousMembership is null)
                    db.VinculosEmpresa.Add(new VinculoEmpresa
                    {
                        EmpresaId = invitation.CompanyId,
                        UsuarioId = actor,
                        Papel = invitation.Role,
                        Estado = EstadoVinculo.Ativo,
                        AcceptedInvitationId = invitation.Id
                    });
                else
                {
                    // Um novo acordo não herda delegações concedidas no vínculo encerrado.
                    var oldGrants = await db.PermissoesVinculo.Where(x => x.VinculoId == previousMembership.Id)
                        .ToListAsync(ct);
                    db.PermissoesVinculo.RemoveRange(oldGrants);
                    previousMembership.Papel = invitation.Role;
                    previousMembership.Estado = EstadoVinculo.Ativo;
                    previousMembership.AcceptedInvitationId = invitation.Id;
                }
            }
            invitation.Status = decision;
            invitation.ResolvedAtUtc = now;
            Audit(actor, invitation.CompanyId, "ConviteEmpresa." + decision, id, now);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(invitation);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw RetryConflict();
        }
    }

    private async Task EnsurePeriodsAvailable(IReadOnlyList<ProposedPeriodInput> proposed,
        Guid inviteeId, DateTime now, CancellationToken ct, Guid? excludeInvitationId = null)
    {
        if (proposed.Count == 0) return;
        var days = proposed.Select(x => x.DayOfWeek).Distinct().ToArray();
        var other = await db.ContractedPeriods.AsNoTracking().Include(x => x.Invitation)
            .Where(x => days.Contains(x.DayOfWeek) && x.Invitation.Id != excludeInvitationId &&
                (x.Invitation.Status == InvitationStatus.Accepted &&
                 db.VinculosEmpresa.Any(v => v.AcceptedInvitationId == x.InvitationId && v.Estado == EstadoVinculo.Ativo) ||
                 x.Invitation.Status == InvitationStatus.Pending && x.Invitation.ExpiresAtUtc > now))
            .ToListAsync(ct);
        if (other.Any(existing => proposed.Any(p => p.DayOfWeek == existing.DayOfWeek &&
            p.SpaceId == existing.SpaceId && Overlaps(p.StartsAt, p.EndsAt, existing.StartsAt, existing.EndsAt))))
            throw new BusinessException(409, "ESPACO_RESERVADO", "Este espaço já está reservado no período proposto.");
        if (other.Any(existing => existing.Invitation.Status == InvitationStatus.Accepted &&
            existing.Invitation.InviteeId == inviteeId && proposed.Any(p => p.DayOfWeek == existing.DayOfWeek &&
                Overlaps(p.StartsAt, p.EndsAt, existing.StartsAt, existing.EndsAt))))
            throw new BusinessException(409, "PROFISSIONAL_OCUPADO", "Esta pessoa já tem horário contratado em outra empresa.");
    }

    private async Task EnsureNoBookedConflicts(Guid inviteeId, IReadOnlyList<ProposedPeriodInput> proposed,
        DateTime now, CancellationToken ct)
    {
        var bookings = await db.ContextBookings.AsNoTracking()
            .Where(x => x.ProfessionalId == inviteeId && x.Status == ContextBookingStatus.Agendado &&
                x.EndsAtUtc > now)
            .Select(x => new { x.Date, x.StartTime, x.EndTime }).ToListAsync(ct);
        if (bookings.Any(b => proposed.Any(p => (int)b.Date.DayOfWeek == p.DayOfWeek &&
            Overlaps(p.StartsAt, p.EndsAt, b.StartTime, b.EndTime))))
            throw new BusinessException(409, "AGENDA_OCUPADA", "Há atendimentos futuros que conflitam com os horários propostos.");
    }

    private static void EnsureNoInternalOverlap(IReadOnlyList<ProposedPeriodInput> proposed)
    {
        for (var i = 0; i < proposed.Count; i++)
            for (var j = i + 1; j < proposed.Count; j++)
                if (proposed[i].DayOfWeek == proposed[j].DayOfWeek &&
                    Overlaps(proposed[i].StartsAt, proposed[i].EndsAt, proposed[j].StartsAt, proposed[j].EndsAt))
                    throw BusinessException.Invalid();
    }

    private static bool Overlaps(TimeOnly startA, TimeOnly endA, TimeOnly startB, TimeOnly endB) =>
        startA < endB && startB < endA;

    private async Task<Empresa> Owner(Guid actor, Guid companyId, CancellationToken ct) =>
        await db.Empresas.SingleOrDefaultAsync(x => x.Id == companyId && x.ProprietarioId == actor, ct)
            ?? throw BusinessException.NotFound();

    private void Audit(Guid actor, Guid company, string action, Guid resource, DateTime now) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = company,
            Action = action,
            ResourceId = resource,
            OccurredAt = now
        });

    internal CompanyInvitationDto Map(CompanyInvitation invitation) =>
        new(invitation.Id, invitation.CompanyId, invitation.Company.Nome, invitation.InviteeId,
            invitation.Invitee.Nome, invitation.Invitee.Email!, invitation.Role.ToString(),
            invitation.Status == InvitationStatus.Pending && invitation.ExpiresAtUtc <= clock.GetUtcNow().UtcDateTime
                ? "Expired" : invitation.Status.ToString(), invitation.ExpiresAtUtc,
            invitation.Periods.OrderBy(x => x.DayOfWeek).ThenBy(x => x.StartsAt)
                .Select(x => new ContractedPeriodDto(x.SpaceId, x.DayOfWeek, x.StartsAt, x.EndsAt, x.Space.Nome)).ToArray(),
            invitation.Invitee.PendingInvitation);

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres)
                return postgres.SqlState is PostgresErrorCodes.SerializationFailure or
                    PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation;
        return false;
    }

    private static BusinessException RetryConflict() =>
        new(409, "CONCORRENCIA_REPETIR", "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
}
