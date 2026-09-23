using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CreateContextBookingInput([Required] Guid? CustomerId, [Required] Guid? ServiceId,
    [Required] DateOnly? Date, [Required] TimeOnly? StartTime);
public sealed record RescheduleContextBookingInput([Required] DateOnly? Date, [Required] TimeOnly? StartTime);
public sealed record ContextBookingDto(Guid Id, Guid CustomerId, string CustomerName, Guid ServiceId,
    string ServiceName, int DurationMinutes, decimal Price, DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, string Status, bool? LateCancellation);
public sealed record PersonalBookingSettingsDto(int CancellationNoticeHours);
public sealed record UpdatePersonalBookingSettingsInput([Required] int? CancellationNoticeHours);

public sealed class ContextBookingService(AppDbContext db, AgendaClock agendaClock, TimeProvider time)
{
    private const int FreeMonthlyLimit = 30;

    public async Task<PersonalBookingSettingsDto> PersonalSettingsAsync(Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == actor, ct)) throw BusinessException.Forbidden();
        return new(await NoticeHours(actor, ct));
    }

    public async Task<PersonalBookingSettingsDto> SetPersonalSettingsAsync(Guid actor,
        UpdatePersonalBookingSettingsInput input, CancellationToken ct)
    {
        if (input.CancellationNoticeHours is not int hours || hours is < 0 or > 168)
            throw BusinessException.Invalid();
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.Forbidden();
        var settings = await db.ContextBookingSettings.SingleOrDefaultAsync(x => x.UserId == actor, ct);
        if (settings is null)
            db.ContextBookingSettings.Add(new ContextBookingSettings { UserId = actor, CancellationNoticeHours = hours });
        else
            settings.CancellationNoticeHours = hours;
        Audit(actor, "AgendaParticular.PrazoAlterado", actor);
        await db.SaveChangesAsync(ct);
        return new(hours);
    }

    public async Task<IReadOnlyList<ContextBookingDto>> PersonalListAsync(Guid actor, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 31) throw BusinessException.Invalid();
        return await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor && x.Date >= from && x.Date <= to)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Select(x => new ContextBookingDto(x.Id, x.CustomerId, x.Customer.Name, x.ServiceId,
                x.ServiceName, x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime,
                x.Status.ToString(), x.LateCancellation)).ToListAsync(ct);
    }

    public async Task<ContextBookingDto> PersonalGetAsync(Guid actor, Guid id, CancellationToken ct) =>
        await db.ContextBookings.AsNoTracking().Where(x => x.PersonalOwnerId == actor && x.Id == id)
            .Select(x => new ContextBookingDto(x.Id, x.CustomerId, x.Customer.Name, x.ServiceId,
                x.ServiceName, x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime,
                x.Status.ToString(), x.LateCancellation)).SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();

    public async Task<ContextBookingDto> PersonalCreateAsync(Guid actor, CreateContextBookingInput input, CancellationToken ct)
    {
        if (input.CustomerId is not Guid customerId || input.ServiceId is not Guid serviceId ||
            input.Date is not DateOnly date || input.StartTime is not TimeOnly start)
            throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await EnsurePersonalActor(actor, ct);
            var customer = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == customerId && x.PersonalOwnerId == actor, ct)
                ?? throw BusinessException.NotFound();
            var service = await db.ContextServices.SingleOrDefaultAsync(x => x.Id == serviceId && x.PersonalOwnerId == actor, ct)
                ?? throw BusinessException.NotFound();
            if (!customer.Active || !service.Active)
                throw new BusinessException(409, "CADASTRO_INATIVO", "O cliente e o serviço precisam estar ativos.");
            var slot = ValidateSlot(date, start, service.DurationMinutes);
            await EnsureOutsideCompanyPeriods(actor, date, start, slot.End, ct);
            await EnsureQuota(actor, date, null, ct);
            var booking = new ContextBooking
            {
                PersonalOwnerId = actor,
                ProfessionalId = actor,
                CustomerId = customerId,
                ServiceId = serviceId,
                ServiceName = service.Name,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price,
                Date = date,
                StartTime = start,
                EndTime = slot.End,
                StartsAtUtc = slot.StartsAtUtc,
                EndsAtUtc = slot.EndsAtUtc,
                CreatedAtUtc = time.GetUtcNow().UtcDateTime
            };
            db.ContextBookings.Add(booking);
            Audit(actor, "AgendamentoContextual.Criado", booking.Id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(booking, customer.Name);
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    public async Task<ContextBookingDto> PersonalRescheduleAsync(Guid actor, Guid id, RescheduleContextBookingInput input, CancellationToken ct)
    {
        if (input.Date is not DateOnly date || input.StartTime is not TimeOnly start) throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var booking = await PersonalScheduled(actor, id, ct);
            var slot = ValidateSlot(date, start, booking.DurationMinutes);
            await EnsureOutsideCompanyPeriods(actor, date, start, slot.End, ct);
            if (booking.Date.Year != date.Year || booking.Date.Month != date.Month)
                await EnsureQuota(actor, date, id, ct);
            booking.Date = date;
            booking.StartTime = start;
            booking.EndTime = slot.End;
            booking.StartsAtUtc = slot.StartsAtUtc;
            booking.EndsAtUtc = slot.EndsAtUtc;
            Audit(actor, "AgendamentoContextual.Remarcado", id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(booking, await CustomerName(booking.CustomerId, ct));
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<ContextBookingDto> PersonalCancelAsync(Guid actor, Guid id, CancellationToken ct)
    {
        var booking = await PersonalScheduled(actor, id, ct);
        booking.Status = ContextBookingStatus.Cancelado;
        booking.CancelledAtUtc = time.GetUtcNow().UtcDateTime;
        var hours = await NoticeHours(actor, ct);
        booking.LateCancellation = booking.StartsAtUtc - booking.CancelledAtUtc.Value < TimeSpan.FromHours(hours);
        Audit(actor, "AgendamentoContextual.Cancelado", id);
        await SaveTransition(ct);
        return Map(booking, await CustomerName(booking.CustomerId, ct));
    }

    public async Task<ContextBookingDto> PersonalFinishAsync(Guid actor, Guid id, ContextBookingStatus status, CancellationToken ct)
    {
        if (status is not (ContextBookingStatus.Concluido or ContextBookingStatus.NaoCompareceu))
            throw BusinessException.Invalid();
        var booking = await PersonalScheduled(actor, id, ct);
        if (booking.StartsAtUtc > time.GetUtcNow().UtcDateTime)
            throw new BusinessException(409, "ATENDIMENTO_FUTURO", "O resultado só pode ser registrado após o início do atendimento.");
        booking.Status = status;
        Audit(actor, status == ContextBookingStatus.Concluido ? "AgendamentoContextual.Concluido" : "AgendamentoContextual.NaoCompareceu", id);
        await SaveTransition(ct);
        return Map(booking, await CustomerName(booking.CustomerId, ct));
    }

    private async Task EnsurePersonalActor(Guid actor, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct)
            ?? throw BusinessException.Forbidden();
        if (user.PrestadorId is not null)
            throw new BusinessException(409, "RECONCILIACAO_LEGADO", "Esta conta ainda precisa conciliar sua agenda antiga antes de criar atendimentos particulares v2.");
    }

    private async Task EnsureQuota(Guid actor, DateOnly date, Guid? ignore, CancellationToken ct)
    {
        var first = new DateOnly(date.Year, date.Month, 1);
        var next = first.AddMonths(1);
        var used = await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == actor && x.Date >= first &&
            x.Date < next && x.Status != ContextBookingStatus.Cancelado && x.Id != ignore, ct);
        if (used >= FreeMonthlyLimit)
            throw new BusinessException(409, "LIMITE_AGENDAMENTOS", "O plano gratuito permite 30 atendimentos particulares por mês.");
    }

    private async Task EnsureOutsideCompanyPeriods(Guid actor, DateOnly date, TimeOnly start,
        TimeOnly end, CancellationToken ct)
    {
        var day = (int)date.DayOfWeek;
        var periods = await db.ContractedPeriods.AsNoTracking()
            .Where(x => x.Invitation.InviteeId == actor &&
                x.Invitation.Status == InvitationStatus.Accepted && x.DayOfWeek == day &&
                db.VinculosEmpresa.Any(v => v.AcceptedInvitationId == x.InvitationId &&
                    v.Estado == EstadoVinculo.Ativo) &&
                x.StartsAt < end && x.EndsAt > start)
            .AnyAsync(ct);
        if (periods)
            throw new BusinessException(409, "HORARIO_CONTRATADO", "Este horário está reservado para uma empresa vinculada.");
    }

    private (TimeOnly End, DateTime StartsAtUtc, DateTime EndsAtUtc) ValidateSlot(DateOnly date, TimeOnly start, int minutes)
    {
        if (minutes is < 1 or > 1439 || start.Ticks % TimeSpan.TicksPerMinute != 0 ||
            start.Ticks + minutes * TimeSpan.TicksPerMinute >= TimeSpan.TicksPerDay)
            throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha um horário válido no mesmo dia.");
        var end = new TimeOnly(start.Ticks + minutes * TimeSpan.TicksPerMinute);
        var localStart = date.ToDateTime(start, DateTimeKind.Unspecified);
        var localEnd = date.ToDateTime(end, DateTimeKind.Unspecified);
        var zone = agendaClock.Zone;
        if (localStart <= agendaClock.LocalNow || zone.IsInvalidTime(localStart) || zone.IsInvalidTime(localEnd) ||
            zone.IsAmbiguousTime(localStart) || zone.IsAmbiguousTime(localEnd))
            throw new BusinessException(400, "HORARIO_INVALIDO", "Escolha um horário futuro válido no fuso da agenda.");
        return (end, TimeZoneInfo.ConvertTimeToUtc(localStart, zone), TimeZoneInfo.ConvertTimeToUtc(localEnd, zone));
    }

    private async Task<ContextBooking> PersonalScheduled(Guid actor, Guid id, CancellationToken ct)
    {
        var booking = await db.ContextBookings.SingleOrDefaultAsync(x => x.Id == id && x.PersonalOwnerId == actor, ct)
            ?? throw BusinessException.NotFound();
        if (booking.Status != ContextBookingStatus.Agendado)
            throw new BusinessException(409, "TRANSICAO_INVALIDA", "Este atendimento não está mais agendado.");
        return booking;
    }

    private async Task SaveTransition(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "TRANSICAO_INVALIDA", "O atendimento foi alterado por outra pessoa. Atualize e tente novamente.");
        }
    }

    private Task<string> CustomerName(Guid id, CancellationToken ct) =>
        db.ContextCustomers.Where(x => x.Id == id).Select(x => x.Name).SingleAsync(ct);

    private async Task<int> NoticeHours(Guid actor, CancellationToken ct) =>
        await db.ContextBookingSettings.AsNoTracking().Where(x => x.UserId == actor)
            .Select(x => (int?)x.CancellationNoticeHours).SingleOrDefaultAsync(ct) ?? 12;

    private void Audit(Guid actor, string action, Guid resourceId) => db.AuditEvents.Add(new AuditEvent
    {
        ActorId = actor,
        Action = action,
        ResourceId = resourceId,
        OccurredAt = time.GetUtcNow().UtcDateTime
    });

    private static BusinessException? DatabaseConflict(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                if (postgres.SqlState == PostgresErrorCodes.ExclusionViolation)
                    return new BusinessException(409, "HORARIO_INDISPONIVEL", "O profissional ou o espaço já está ocupado neste horário.");
                if (postgres.SqlState == PostgresErrorCodes.SerializationFailure)
                    return new BusinessException(409, "CONCORRENCIA_REPETIR", "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
            }
        }
        return null;
    }

    private static ContextBookingDto Map(ContextBooking booking, string customerName) =>
        new(booking.Id, booking.CustomerId, customerName, booking.ServiceId, booking.ServiceName,
            booking.DurationMinutes, booking.Price, booking.Date, booking.StartTime, booking.EndTime,
            booking.Status.ToString(), booking.LateCancellation);
}
