using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Companies;

public sealed record RequestMembershipExitInput([Required] DateOnly? DesiredExitDate);
public sealed record MembershipExitRequestDto(Guid Id, Guid MembershipId, Guid CompanyId,
    Guid ProfessionalId, string ProfessionalName, DateOnly DesiredExitDate, string Status,
    DateTime RequestedAtUtc, DateTime? DecidedAtUtc, bool ManualSupportAvailable);
public sealed record AffectedExitBookingDto(Guid Id, DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, string SpaceName, string ServiceName);

public sealed class MembershipExitService(AppDbContext db, AgendaClock agendaClock,
    TimeProvider clock)
{
    public async Task<MembershipExitRequestDto> RequestAsync(Guid actor, Guid companyId,
        RequestMembershipExitInput input, CancellationToken ct)
    {
        if (input.DesiredExitDate is not DateOnly date ||
            date < DateOnly.FromDateTime(agendaClock.LocalNow)) throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var membership = await db.VinculosEmpresa.Include(x => x.Usuario)
                .SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.UsuarioId == actor &&
                    x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo &&
                    x.Usuario.AccessEnabled && !x.Usuario.PendingInvitation, ct)
                ?? throw BusinessException.NotFound();
            if (await db.MembershipExitRequests.AnyAsync(x => x.MembershipId == membership.Id &&
                (x.Status == MembershipExitStatus.Pending ||
                 x.Status == MembershipExitStatus.Approved), ct))
                throw new BusinessException(409, "SAIDA_PENDENTE",
                    "Resolva a solicitação de saída atual antes de pedir outra.");
            var now = clock.GetUtcNow().UtcDateTime;
            var request = new MembershipExitRequest
            {
                MembershipId = membership.Id,
                Membership = membership,
                DesiredExitDate = date,
                RequestedAtUtc = now
            };
            db.MembershipExitRequests.Add(request);
            Audit(actor, companyId, "VinculoEmpresa.SaidaSolicitada", request.Id, now);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(request, now);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
    }

    public async Task<IReadOnlyList<MembershipExitRequestDto>> MineAsync(Guid actor,
        Guid companyId, CancellationToken ct)
    {
        var membership = await db.VinculosEmpresa.AsNoTracking().SingleOrDefaultAsync(x =>
            x.EmpresaId == companyId && x.UsuarioId == actor &&
            x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct)
            ?? throw BusinessException.NotFound();
        var requests = await Requests().Where(x => x.MembershipId == membership.Id)
            .OrderByDescending(x => x.RequestedAtUtc).ThenByDescending(x => x.Id)
            .ToArrayAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        return requests.Select(x => Map(x, now)).ToArray();
    }

    public async Task<IReadOnlyList<MembershipExitRequestDto>> ForCompanyAsync(Guid actor,
        Guid companyId, CancellationToken ct)
    {
        await Owner(actor, companyId, ct);
        var requests = await Requests().Where(x => x.Membership.EmpresaId == companyId)
            .OrderByDescending(x => x.RequestedAtUtc).ThenByDescending(x => x.Id)
            .ToArrayAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        return requests.Select(x => Map(x, now)).ToArray();
    }

    public Task<MembershipExitRequestDto> ApproveAsync(Guid actor, Guid companyId,
        Guid requestId, CancellationToken ct) => DecideAsync(actor, companyId, requestId,
            MembershipExitStatus.Approved, ct);

    public Task<MembershipExitRequestDto> DeclineAsync(Guid actor, Guid companyId,
        Guid requestId, CancellationToken ct) => DecideAsync(actor, companyId, requestId,
            MembershipExitStatus.Declined, ct);

    private async Task<MembershipExitRequestDto> DecideAsync(Guid actor, Guid companyId,
        Guid requestId, MembershipExitStatus decision, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await Owner(actor, companyId, ct);
            var request = await Requests().SingleOrDefaultAsync(x => x.Id == requestId &&
                x.Membership.EmpresaId == companyId, ct) ?? throw BusinessException.NotFound();
            if (request.Status != MembershipExitStatus.Pending ||
                request.Membership.Estado != EstadoVinculo.Ativo ||
                request.Membership.Papel != PapelVinculo.Profissional)
                throw new BusinessException(409, "SAIDA_INDISPONIVEL",
                    "Esta solicitação não pode mais ser decidida.");
            var now = clock.GetUtcNow().UtcDateTime;
            if (decision == MembershipExitStatus.Approved)
            {
                await AffectedCoreAsync(request, now, ct);
                await InvalidatePendingChangesAsync(request, actor, now, ct);
            }
            request.Status = decision;
            request.DecidedAtUtc = now;
            request.DecidedById = actor;
            Audit(actor, companyId, decision == MembershipExitStatus.Approved ?
                "VinculoEmpresa.SaidaAprovada" : "VinculoEmpresa.SaidaRecusada", request.Id, now);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(request, now);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw RetryConflict();
        }
    }

    public async Task<IReadOnlyList<AffectedExitBookingDto>> AffectedAsync(Guid actor,
        Guid companyId, Guid requestId, CancellationToken ct)
    {
        var request = await Requests().SingleOrDefaultAsync(x => x.Id == requestId &&
            x.Membership.EmpresaId == companyId, ct) ?? throw BusinessException.NotFound();
        if (actor != request.Membership.UsuarioId)
            await Owner(actor, companyId, ct);
        else if (request.Membership.Estado != EstadoVinculo.Ativo)
            throw BusinessException.NotFound();
        if (request.Status is not (MembershipExitStatus.Pending or MembershipExitStatus.Approved))
            throw new BusinessException(409, "SAIDA_INDISPONIVEL",
                "A solicitação não está mais em resolução.");
        return await AffectedCoreAsync(request, clock.GetUtcNow().UtcDateTime, ct);
    }

    private async Task<IReadOnlyList<AffectedExitBookingDto>> AffectedCoreAsync(
        MembershipExitRequest request, DateTime now, CancellationToken ct) =>
        await db.ContextBookings.AsNoTracking().Where(x =>
                x.CompanyId == request.Membership.EmpresaId &&
                x.ProfessionalId == request.Membership.UsuarioId &&
                x.Status == ContextBookingStatus.Agendado &&
                x.Date >= request.DesiredExitDate && x.EndsAtUtc > now)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Select(x => new AffectedExitBookingDto(x.Id, x.Date, x.StartTime, x.EndTime,
                x.Space!.Nome, x.ServiceName)).ToArrayAsync(ct);

    private async Task InvalidatePendingChangesAsync(MembershipExitRequest request,
        Guid actor, DateTime now, CancellationToken ct)
    {
        var membership = request.Membership;
        if (membership.AcceptedInvitationId is Guid acceptedId)
        {
            var amendments = await db.CompanyInvitations.Where(x =>
                x.ReplacesInvitationId == acceptedId &&
                x.CompanyId == membership.EmpresaId && x.InviteeId == membership.UsuarioId &&
                x.Status == InvitationStatus.Pending).ToListAsync(ct);
            foreach (var amendment in amendments)
            {
                amendment.Status = InvitationStatus.Revoked;
                amendment.ResolvedAtUtc = now;
                Audit(actor, membership.EmpresaId, "AcordoEmpresa.AlteracaoInvalidadaPelaSaida",
                    amendment.Id, now);
            }
        }
        var proposals = await db.BookingChangeProposals.Where(x =>
            x.CompanyId == membership.EmpresaId && x.ProfessionalId == membership.UsuarioId &&
            x.Date >= request.DesiredExitDate && x.Status == BookingProposalStatus.Pending)
            .ToListAsync(ct);
        foreach (var proposal in proposals)
        {
            proposal.Status = BookingProposalStatus.Invalidated;
            proposal.DecidedAtUtc = now;
            await NotificationPlanner.CancelProposalNoticeAsync(db, proposal.Id, ct);
            Audit(actor, membership.EmpresaId, "PropostaAtendimento.InvalidadaPelaSaida",
                proposal.Id, now);
        }
    }

    private IQueryable<MembershipExitRequest> Requests() =>
        db.MembershipExitRequests.Include(x => x.Membership).ThenInclude(x => x.Usuario);

    private async Task Owner(Guid actor, Guid companyId, CancellationToken ct)
    {
        if (!await db.Empresas.AnyAsync(x => x.Id == companyId && x.ProprietarioId == actor, ct))
            throw BusinessException.NotFound();
    }

    private void Audit(Guid actor, Guid companyId, string action, Guid requestId, DateTime now) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = companyId,
            Action = action,
            ResourceId = requestId,
            OccurredAt = now
        });

    private static MembershipExitRequestDto Map(MembershipExitRequest request, DateTime now) =>
        new(request.Id, request.MembershipId, request.Membership.EmpresaId,
            request.Membership.UsuarioId, request.Membership.Usuario.Nome,
            request.DesiredExitDate, request.Status.ToString(), request.RequestedAtUtc,
            request.DecidedAtUtc, request.Status == MembershipExitStatus.Pending &&
                request.RequestedAtUtc <= now.AddDays(-7));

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

    private static BusinessException RetryConflict() =>
        new(409, "CONCORRENCIA_REPETIR", "O vínculo mudou ao mesmo tempo. Atualize e tente novamente.");
}
