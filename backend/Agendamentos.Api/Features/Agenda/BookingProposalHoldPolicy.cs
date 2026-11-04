using Agendamentos.Api.Accounts;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed class BookingProposalHoldPolicy(AppDbContext db, TimeProvider clock)
{
    public async Task EnsureAvailableAsync(Guid professionalId, Guid? companyId, Guid? spaceId,
        Guid customerId, DateTime startsAtUtc, DateTime endsAtUtc, Guid? exceptBookingId,
        CancellationToken ct)
    {
        if (companyId is null && await db.Set<PersonalTimeBlock>().AnyAsync(x => x.OwnerId == professionalId &&
            x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc, ct))
            throw new BusinessException(409, "HORARIO_BLOQUEADO",
                "Este horário está bloqueado na sua agenda. Remova o bloqueio ou escolha outro horário.");
        var now = clock.GetUtcNow().UtcDateTime;
        var proposals = db.BookingChangeProposals.Where(x => x.Status == BookingProposalStatus.Pending &&
            x.ExpiresAtUtc > now &&
            x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc &&
            (x.ProfessionalId == professionalId ||
                companyId != null && x.CompanyId == companyId &&
                    (x.SpaceId == spaceId || x.IdentityCustomerId == customerId)));
        if (exceptBookingId is Guid bookingId)
            proposals = proposals.Where(x => x.BookingId != bookingId);
        if (await proposals.AnyAsync(ct))
            throw new BusinessException(409, "HORARIO_EM_PROPOSTA",
                "Este horário está reservado temporariamente para uma proposta. Atualize a agenda.");
    }

    public async Task ExpireForBookingOrSlotAsync(Guid bookingId, Guid professionalId,
        Guid? companyId, Guid? spaceId, Guid customerId, DateTime startsAtUtc,
        DateTime endsAtUtc, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expired = await db.BookingChangeProposals.Where(x =>
            x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc <= now &&
            (x.BookingId == bookingId ||
                x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc &&
                (x.ProfessionalId == professionalId ||
                    companyId != null && x.CompanyId == companyId &&
                    (x.SpaceId == spaceId || x.IdentityCustomerId == customerId)))).ToListAsync(ct);
        foreach (var proposal in expired)
        {
            await ValidateIdentityAsync(proposal, ct);
            ChangeStatus(proposal, BookingProposalStatus.Expired, now);
            await NotificationPlanner.CancelProposalNoticeAsync(db, proposal.Id, ct);
        }
    }

    public async Task InvalidateForBookingAsync(Guid bookingId, CancellationToken ct)
    {
        var pending = await db.BookingChangeProposals.Where(x => x.BookingId == bookingId &&
            x.Status == BookingProposalStatus.Pending).ToListAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var proposal in pending)
        {
            await ValidateIdentityAsync(proposal, ct);
            ChangeStatus(proposal, BookingProposalStatus.Invalidated, now);
            await NotificationPlanner.CancelProposalNoticeAsync(db, proposal.Id, ct);
        }
    }

    private void ChangeStatus(BookingChangeProposal proposal, BookingProposalStatus status, DateTime now)
    {
        proposal.Status = status;
        proposal.DecidedAtUtc = now;
        db.AuditEvents.Add(new AuditEvent
        {
            EmpresaId = proposal.CompanyId,
            Action = status == BookingProposalStatus.Expired ? "PropostaAtendimento.Expirada" :
                "PropostaAtendimento.Invalidada",
            ResourceId = proposal.Id,
            OccurredAt = now
        });
    }

    private async Task ValidateIdentityAsync(BookingChangeProposal proposal, CancellationToken ct)
    {
        await CustomerIdentityResolver.EnsureProjectionAsync(db, proposal.CustomerId,
            proposal.IdentityCustomerId, proposal.PersonalOwnerId, proposal.CompanyId, ct);
    }
}
