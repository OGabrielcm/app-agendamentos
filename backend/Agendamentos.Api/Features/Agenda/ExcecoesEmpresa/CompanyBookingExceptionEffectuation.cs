using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed partial class CompanyBookingExceptionProposalService
{
    private sealed record PreparedExceptionBooking(ContextBooking Booking, BookingFinancialSnapshot Snapshot,
        ContextCustomer Customer, Empresa Company, SubscriptionPaidCycle[] Cycles, int ActiveSpaces)
    {
        public bool CanOperate(DateTime now) => PlanEntitlementService.Operational(Company, Cycles, now) &&
            ActiveSpaces <= (PlanEntitlementService.Active(Cycles, now)?.SpaceLimit ?? Company.LimiteEspacos);
    }

    private async Task<PreparedExceptionBooking> PrepareBookingAsync(AppDbContext db, Guid actor,
        CompanyBookingExceptionProposal p, VinculoEmpresa membership, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ClientesContextuais\" WHERE \"Id\" = {p.CustomerId} FOR SHARE", ct);
        await CustomerIdentityResolver.EnsureProjectionAsync(db, p.CustomerId, p.IdentityCustomerId, null, p.CompanyId, ct);
        var customer = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == p.CustomerId &&
            x.CompanyId == p.CompanyId && x.PersonalOwnerId == null, ct) ?? throw BusinessException.NotFound();
        if (!customer.Active) throw Conflict("CADASTRO_INATIVO");
        var preview = await new CompanyBookingExceptionPreviewService.Reader(db, contexts, clock, agendaClock)
            .PreviewAsync(actor, p.CompanyId, new(p.ProfessionalId, p.SpaceId, p.ServiceId, p.Date, p.StartTime), ct, p);
        if (!preview.CanPrepareException)
        {
            var reversible = preview.Conflicts.FirstOrDefault(x => x.Code is "ASSINATURA_INATIVA" or
                "SERVICO_INDISPONIVEL" or "ESPACO_INDISPONIVEL");
            throw Conflict(reversible?.Code ?? "M2_HORARIO_INDISPONIVEL");
        }
        var company = await db.Empresas.AsNoTracking().SingleAsync(x => x.Id == p.CompanyId, ct);
        var cycles = await PlanEntitlementPolicy.CompanyCyclesAsync(db, p.CompanyId, ct);
        var activeSpaces = await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == p.CompanyId && x.Ativo, ct);
        var terms = new FinancialTermsService(db, clock, agendaClock, contexts);
        var snapshots = new BookingFinancialSnapshotService(db, terms, contexts, clock);
        var holds = new BookingProposalHoldPolicy(db, clock);
        var bookings = new CompanyBookingService(db, new CompanyService(db, clock), agendaClock,
            new NotificationPlanner(db, clock, agendaClock), holds, new MembershipExitPolicy(db), clock, snapshots);
        bool overlap;
        try
        {
            overlap = await bookings.CustomerOverlap(company, p.IdentityCustomerId, p.StartsAtUtc,
                p.EndsAtUtc, p.ConfirmSimultaneous, ct);
            await holds.EnsureAvailableAsync(p.ProfessionalId, p.CompanyId, p.SpaceId, p.IdentityCustomerId,
                p.StartsAtUtc, p.EndsAtUtc, null, ct);
        }
        catch (BusinessException error) when (error.Status == 409) { throw Conflict("M2_HORARIO_INDISPONIVEL"); }
        var booking = new ContextBooking
        {
            CompanyId = p.CompanyId,
            ProfessionalId = p.ProfessionalId,
            SpaceId = p.SpaceId,
            CustomerId = p.CustomerId,
            IdentityCustomerId = p.IdentityCustomerId,
            ServiceId = p.ServiceId,
            ServiceName = p.ServiceName,
            DurationMinutes = p.DurationMinutes,
            Price = p.Price,
            Date = p.Date,
            StartTime = p.StartTime,
            EndTime = p.EndTime,
            StartsAtUtc = p.StartsAtUtc,
            EndsAtUtc = p.EndsAtUtc,
            CreatedAtUtc = CompanyBookingExceptionDigests.PersistedInstant(clock.GetUtcNow().UtcDateTime),
            AllowCustomerOverlap = overlap
        };
        db.ContextBookings.Add(booking);
        await snapshots.CaptureAsync(actor, booking, membership, ct);
        var snapshot = db.Set<BookingFinancialSnapshot>().Local.Single(x => x.BookingId == booking.Id);
        return new(booking, snapshot, customer, company, cycles, activeSpaces);
    }

    private void Effectivate(AppDbContext db, Guid actor, CompanyBookingExceptionProposal p,
        CompanyBookingExceptionDecision acceptance, PreparedExceptionBooking prepared, DateTime now)
    {
        prepared.Booking.CreatedAtUtc = now;
        prepared.Snapshot.CapturedAtUtc = now;
        p.BookingId = prepared.Booking.Id;
        db.CompanyBookingExceptionDecisions.Add(new CompanyBookingExceptionDecision
        {
            ProposalId = p.Id,
            Kind = CompanyBookingExceptionDecisionKind.Effectivate,
            ActorId = actor,
            FactsDigest = p.FactsDigest,
            ActedAsProfessional = acceptance.ActedAsProfessional,
            ActedAsOwner = acceptance.ActedAsOwner,
            ObservedOwnerId = acceptance.ObservedOwnerId,
            ObservedMembershipId = acceptance.ObservedMembershipId,
            ObservedCurrentInvitationId = acceptance.ObservedCurrentInvitationId,
            ObservedRootInvitationId = acceptance.ObservedRootInvitationId,
            FromStatus = acceptance.FromStatus,
            ToStatus = CompanyBookingExceptionStatus.Effective,
            CausalAtUtc = now,
            RecordedAtUtc = now,
            TriggeredByDecisionId = acceptance.Id
        });
        foreach (var (action, resource) in new[] { ("ExcecaoAgenda.Efetivada", p.Id),
            ("AgendamentoEmpresa.Criado", prepared.Booking.Id) })
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                EmpresaId = p.CompanyId,
                ResourceId = resource,
                Action = action,
                OccurredAt = now
            });
        if (prepared.Booking.AllowCustomerOverlap)
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                EmpresaId = p.CompanyId,
                ResourceId = prepared.Booking.Id,
                Action = "AgendamentoEmpresa.SimultaneidadeConfirmada",
                OccurredAt = now
            });
        new NotificationPlanner(db, clock, agendaClock).BookingCreated(prepared.Booking, prepared.Customer);
    }
}
