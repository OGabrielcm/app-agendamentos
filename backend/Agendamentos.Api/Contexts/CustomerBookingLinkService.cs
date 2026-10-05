using System.ComponentModel.DataAnnotations;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed record CustomerBookingLinkDto(string Token, string CustomerName, string Mobile);
public sealed record CustomerBookingLinkInput([Required, StringLength(64, MinimumLength = 64)] string Token);
public sealed record CustomerCancelBookingInput([Required, StringLength(64, MinimumLength = 64)] string Token,
    [StringLength(500)] string? Note);
public sealed record CustomerBookingViewDto(string CustomerName, string ServiceName,
    string ProfessionalName, string? CompanyName, DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, string Status, bool CanCancel, bool LateIfCancelledNow,
    bool? LateCancellation, CustomerBookingProposalDto? Proposal = null,
    string? SpaceName = null);
public sealed record CustomerBookingProposalDto(DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, DateTime ExpiresAtUtc, string ProfessionalName, string? SpaceName);

public sealed class CustomerBookingLinkService(AppDbContext db, CompanyService companies,
    NotificationPlanner notifications, BookingProposalHoldPolicy holds, TimeProvider clock)
{
    public async Task<CustomerBookingLinkDto> IssuePersonalAsync(Guid actor, Guid bookingId,
        CancellationToken ct)
    {
        var booking = await db.ContextBookings.Include(x => x.Customer)
            .SingleOrDefaultAsync(x => x.Id == bookingId && x.PersonalOwnerId == actor, ct)
            ?? throw BusinessException.NotFound();
        return await Issue(booking, actor, ct);
    }

    public async Task<CustomerBookingLinkDto> IssueCompanyAsync(Guid actor, Guid companyId,
        Guid bookingId, CancellationToken ct)
    {
        await companies.GetAsync(actor, companyId, ct);
        var booking = await db.ContextBookings.Include(x => x.Customer)
            .SingleOrDefaultAsync(x => x.Id == bookingId && x.CompanyId == companyId, ct)
            ?? throw BusinessException.NotFound();
        if (!await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct) &&
            !(booking.ProfessionalId == actor &&
              await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId &&
                  x.UsuarioId == actor && x.Papel == PapelVinculo.Profissional &&
                  x.Estado == EstadoVinculo.Ativo, ct)))
            throw BusinessException.NotFound();
        return await Issue(booking, actor, ct);
    }

    public async Task<CustomerBookingViewDto> ReadAsync(string token, CancellationToken ct)
    {
        var booking = await ResolveAsync(token, ct);
        return await View(booking, ct);
    }

    public Task<CustomerBookingViewDto> CancelAsync(string token, string? note,
        CancellationToken ct)
        => ContextBookingService.RunCancellationAsync(db, async () =>
        {
            if (note?.Trim().Length > 500) throw BusinessException.Invalid();
            var booking = await ResolveAsync(token, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            if (booking.Status != ContextBookingStatus.Agendado || booking.StartsAtUtc <= now)
                throw new BusinessException(409, "CANCELAMENTO_INDISPONIVEL",
                    "Este atendimento não pode mais ser cancelado pelo link.");
            var noticeHours = booking.CompanyId is Guid companyId
                ? await db.Empresas.AsNoTracking().Where(x => x.Id == companyId)
                    .Select(x => x.CancellationNoticeHours).SingleAsync(ct)
                : await db.ContextBookingSettings.AsNoTracking()
                    .Where(x => x.UserId == booking.PersonalOwnerId)
                    .Select(x => (int?)x.CancellationNoticeHours).SingleOrDefaultAsync(ct) ?? 12;
            booking.Status = ContextBookingStatus.Cancelado;
            booking.CancelledAtUtc = now;
            booking.LateCancellation = booking.StartsAtUtc - now < TimeSpan.FromHours(noticeHours);
            booking.CancelledByCustomer = true;
            booking.CancellationNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = booking.CompanyId,
                Action = "AgendamentoCliente.Cancelado",
                ResourceId = booking.Id,
                OccurredAt = now
            });
            await holds.InvalidateForBookingAsync(booking.Id, ct);
            await notifications.BookingCancelledAsync(booking, booking.Customer, ct);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException)
            {
                throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                    "O atendimento mudou. Atualize antes de tentar novamente.");
            }
            return await View(booking, ct);
        }, ct);

    private async Task<CustomerBookingLinkDto> Issue(ContextBooking booking, Guid actor,
        CancellationToken ct)
    {
        if (booking.Status != ContextBookingStatus.Agendado ||
            booking.StartsAtUtc <= clock.GetUtcNow().UtcDateTime)
            throw new BusinessException(409, "LINK_INDISPONIVEL",
                "O link só pode ser gerado para um atendimento futuro agendado.");
        var token = AccountSecrets.Create();
        booking.CustomerLinkHash = AccountSecrets.Hash(token)!;
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = booking.CompanyId,
            Action = "AgendamentoCliente.LinkGerado",
            ResourceId = booking.Id,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "Outro link foi gerado. Atualize e tente novamente.");
        }
        return new(token, booking.Customer.Name, booking.Customer.Mobile);
    }

    internal async Task<ContextBooking> ResolveAsync(string token, CancellationToken ct)
    {
        var hash = AccountSecrets.Hash(token);
        if (hash is null) throw BusinessException.NotFound();
        var booking = await db.ContextBookings
            .Include(x => x.Customer).Include(x => x.Professional).Include(x => x.Company)
            .Include(x => x.Space)
            .SingleOrDefaultAsync(x => x.CustomerLinkHash == hash, ct);
        if (booking is null || booking.EndsAtUtc <= clock.GetUtcNow().UtcDateTime)
            throw BusinessException.NotFound();
        return booking;
    }

    private async Task<CustomerBookingViewDto> View(ContextBooking booking, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var proposal = booking.Status == ContextBookingStatus.Agendado
            ? await db.BookingChangeProposals.AsNoTracking()
                .Where(x => x.BookingId == booking.Id && x.Status == BookingProposalStatus.Pending &&
                    x.ExpiresAtUtc > now && x.OriginalStartsAtUtc == booking.StartsAtUtc &&
                    x.OriginalEndsAtUtc == booking.EndsAtUtc)
                .Select(x => new CustomerBookingProposalDto(x.Date, x.StartTime, x.EndTime,
                    x.ExpiresAtUtc, x.Professional.Nome,
                    x.SpaceId == null ? null : x.Space!.Nome)).SingleOrDefaultAsync(ct)
            : null;
        var noticeHours = booking.CompanyId is Guid companyId
            ? await db.Empresas.AsNoTracking().Where(x => x.Id == companyId)
                .Select(x => x.CancellationNoticeHours).SingleAsync(ct)
            : await db.ContextBookingSettings.AsNoTracking()
                .Where(x => x.UserId == booking.PersonalOwnerId)
                .Select(x => (int?)x.CancellationNoticeHours).SingleOrDefaultAsync(ct) ?? 12;
        return new(booking.Customer.Name, booking.ServiceName, booking.Professional.Nome,
            booking.Company?.Nome, booking.Date, booking.StartTime, booking.EndTime,
            booking.Status.ToString(), booking.Status == ContextBookingStatus.Agendado &&
            booking.StartsAtUtc > now,
            booking.StartsAtUtc - now < TimeSpan.FromHours(noticeHours),
            booking.LateCancellation, proposal, booking.Space?.Nome);
    }
}
