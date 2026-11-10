using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CreateContextBookingInput([Required] Guid? CustomerId, [Required] Guid? ServiceId,
    [Required] DateOnly? Date, [Required] TimeOnly? StartTime, string? Note = null);
public sealed record ContextBookingDto(Guid Id, Guid CustomerId, string CustomerName, Guid ServiceId,
    string ServiceName, int DurationMinutes, decimal Price, DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, string Status, bool? LateCancellation, Guid? SeriesId, int? SeriesIndex,
    string? Note, DateTime? ConfirmedAtUtc, DateTime? ArrivedAtUtc);
public sealed record SeriesOccurrenceInput([Required] DateOnly? Date, [Required] TimeOnly? StartTime);
public sealed record PersonalSeriesInput([Required] Guid? CustomerId, [Required] Guid? ServiceId,
    [Required] IReadOnlyList<SeriesOccurrenceInput>? Occurrences);
public sealed record SeriesOccurrencePreviewDto(int Index, DateOnly Date, TimeOnly StartTime,
    TimeOnly? EndTime, bool CanCreate, string? IssueCode, string? Issue);
public sealed record PersonalSeriesPreviewDto(bool CanCreate,
    IReadOnlyList<SeriesOccurrencePreviewDto> Occurrences);
public sealed record PersonalSeriesCreatedDto(Guid SeriesId, IReadOnlyList<ContextBookingDto> Bookings);
public sealed record PersonalBookingSettingsDto(int CancellationNoticeHours);
public sealed record UpdatePersonalBookingSettingsInput([Required] int? CancellationNoticeHours);

public sealed class ContextBookingService(AppDbContext db, AgendaClock agendaClock,
    NotificationPlanner notifications, BookingProposalHoldPolicy holds, TimeProvider time,
    BookingFinancialSnapshotService financialSnapshots)
{
    private const int FreeMonthlyLimit = PlanEntitlementService.FreeMonthlyBookingLimit;
    public const string ConfirmationUsedAction = "Mcp.ConfirmacaoUsada";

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
                x.Status.ToString(), x.LateCancellation, x.SeriesId, x.SeriesIndex, x.Note,
                x.ConfirmedAtUtc, x.ArrivedAtUtc)).ToListAsync(ct);
    }

    public async Task<ContextBookingDto> PersonalGetAsync(Guid actor, Guid id, CancellationToken ct) =>
        await db.ContextBookings.AsNoTracking().Where(x => x.PersonalOwnerId == actor && x.Id == id)
            .Select(x => new ContextBookingDto(x.Id, x.CustomerId, x.Customer.Name, x.ServiceId,
                x.ServiceName, x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime,
                x.Status.ToString(), x.LateCancellation, x.SeriesId, x.SeriesIndex, x.Note,
                x.ConfirmedAtUtc, x.ArrivedAtUtc)).SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();

    public async Task<ContextBookingDto> PersonalCreateAsync(Guid actor, CreateContextBookingInput input, CancellationToken ct,
        int? expectedDurationMinutes = null, Guid? confirmationId = null)
    {
        if (input.CustomerId is not Guid customerId || input.ServiceId is not Guid serviceId ||
            input.Date is not DateOnly date || input.StartTime is not TimeOnly start)
            throw BusinessException.Invalid();
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (note is { Length: > 500 }) throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await EnsurePersonalActor(actor, ct);
            var customer = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == customerId && x.PersonalOwnerId == actor, ct)
                ?? throw BusinessException.NotFound();
            var identityCustomerId = await CustomerIdentityResolver.ResolveAsync(db, customerId, actor, null, ct);
            if (identityCustomerId != customer.Id)
                customer = await db.ContextCustomers.SingleOrDefaultAsync(x =>
                    x.Id == identityCustomerId && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
            var service = await db.ContextServices.SingleOrDefaultAsync(x => x.Id == serviceId && x.PersonalOwnerId == actor, ct)
                ?? throw BusinessException.NotFound();
            if (!customer.Active || !service.Active)
                throw new BusinessException(409, "CADASTRO_INATIVO", "O cliente e o serviço precisam estar ativos.");
            if (confirmationId is Guid confirmation)
            {
                if (await db.AuditEvents.AnyAsync(x => x.Action == ConfirmationUsedAction &&
                        x.ResourceId == confirmation && x.ActorId == actor, ct))
                    throw new BusinessException(409, "CONFIRMACAO_USADA",
                        "Esta confirmação já foi usada. Peça uma nova prévia.");
                Audit(actor, ConfirmationUsedAction, confirmation);
            }
            if (expectedDurationMinutes is int expected && expected != service.DurationMinutes)
                throw new BusinessException(409, "PREVIA_DESATUALIZADA",
                    "A duração do serviço mudou depois da prévia. Peça uma nova prévia.");
            var slot = BookingSlotValidator.Validate(date, start, service.DurationMinutes, agendaClock);
            await EnsureOutsideCompanyPeriods(actor, date, start, slot.End, ct);
            await EnsureQuota(actor, date, ct);
            await holds.EnsureAvailableAsync(actor, null, null, identityCustomerId,
                slot.StartsAtUtc, slot.EndsAtUtc, null, ct);
            var booking = new ContextBooking
            {
                PersonalOwnerId = actor,
                ProfessionalId = actor,
                CustomerId = identityCustomerId,
                IdentityCustomerId = identityCustomerId,
                ServiceId = serviceId,
                ServiceName = service.Name,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price,
                Date = date,
                StartTime = start,
                EndTime = slot.End,
                StartsAtUtc = slot.StartsAtUtc,
                EndsAtUtc = slot.EndsAtUtc,
                CreatedAtUtc = time.GetUtcNow().UtcDateTime,
                Note = note
            };
            db.ContextBookings.Add(booking);
            await financialSnapshots.CaptureAsync(actor, booking, null, ct);
            Audit(actor, "AgendamentoContextual.Criado", booking.Id);
            notifications.BookingCreated(booking, customer);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(booking, customer.Name);
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    public async Task<PersonalSeriesPreviewDto> PersonalSeriesPreviewAsync(Guid actor,
        PersonalSeriesInput input, CancellationToken ct)
    {
        if (input.CustomerId is not Guid customerId || input.ServiceId is not Guid serviceId ||
            input.Occurrences is not { Count: >= 1 and <= 120 } occurrences ||
            occurrences.Any(x => x is null || x.Date is null || x.StartTime is null))
            throw BusinessException.Invalid();
        await EnsurePersonalActor(actor, ct);
        var customer = await db.ContextCustomers.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == customerId && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
        var identityCustomerId = await CustomerIdentityResolver.ResolveAsync(db, customerId, actor, null, ct);
        if (identityCustomerId != customer.Id)
            customer = await db.ContextCustomers.AsNoTracking().SingleOrDefaultAsync(x =>
                x.Id == identityCustomerId && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
        var service = await db.ContextServices.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == serviceId && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
        if (!customer.Active || !service.Active)
            throw new BusinessException(409, "CADASTRO_INATIVO", "O cliente e o serviço precisam estar ativos.");

        var firstDate = occurrences.Min(x => x.Date!.Value);
        var lastDate = occurrences.Max(x => x.Date!.Value);
        if (lastDate.Year == 9999) throw BusinessException.Invalid();
        var firstMonth = new DateOnly(firstDate.Year, firstDate.Month, 1);
        var afterLastMonth = new DateOnly(lastDate.Year, lastDate.Month, 1).AddMonths(1);
        var usedDates = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor && x.Date >= firstMonth &&
                x.Date < afterLastMonth && x.Status != ContextBookingStatus.Cancelado)
            .Select(x => x.Date).ToListAsync(ct);
        var paid = await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, actor, time.GetUtcNow().UtcDateTime, ct);
        var usedByMonth = usedDates.GroupBy(x => (x.Year, x.Month))
            .ToDictionary(x => x.Key, x => x.Count());
        var occupied = await db.ContextBookings.AsNoTracking()
            .Where(x => x.ProfessionalId == actor && x.Date >= firstDate && x.Date <= lastDate &&
                x.Status != ContextBookingStatus.Cancelado)
            .Select(x => new { x.StartsAtUtc, x.EndsAtUtc }).ToListAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        var held = await db.BookingChangeProposals.AsNoTracking()
            .Where(x => x.ProfessionalId == actor && x.Date >= firstDate && x.Date <= lastDate &&
                x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now)
            .Select(x => new { x.StartsAtUtc, x.EndsAtUtc }).ToListAsync(ct);
        var blocked = await db.Set<PersonalTimeBlock>().AsNoTracking()
            .Where(x => x.OwnerId == actor && x.Date >= firstDate && x.Date <= lastDate)
            .Select(x => new { x.StartsAtUtc, x.EndsAtUtc }).ToListAsync(ct);
        var contracted = await db.ContractedPeriods.AsNoTracking()
            .Where(x => x.Invitation.InviteeId == actor &&
                x.Invitation.Status == InvitationStatus.Accepted &&
                db.VinculosEmpresa.Any(v => v.AcceptedInvitationId == x.InvitationId &&
                    v.Estado == EstadoVinculo.Ativo))
            .Select(x => new { x.DayOfWeek, x.StartsAt, x.EndsAt }).ToListAsync(ct);
        var proposed = new List<(DateTime Start, DateTime End)>();
        var results = new List<SeriesOccurrencePreviewDto>(occurrences.Count);
        for (var index = 0; index < occurrences.Count; index++)
        {
            var date = occurrences[index].Date!.Value;
            var start = occurrences[index].StartTime!.Value;
            TimeOnly end;
            DateTime startsAtUtc;
            DateTime endsAtUtc;
            try
            {
                (end, startsAtUtc, endsAtUtc) = BookingSlotValidator.Validate(date, start,
                    service.DurationMinutes, agendaClock);
            }
            catch (BusinessException error)
            {
                results.Add(new(index + 1, date, start, null, false, error.Code, error.Message));
                continue;
            }

            string? issueCode = null;
            string? issue = null;
            if (contracted.Any(x => x.DayOfWeek == (int)date.DayOfWeek &&
                x.StartsAt < end && x.EndsAt > start))
            {
                issueCode = "HORARIO_CONTRATADO";
                issue = "Este horário está reservado para uma empresa vinculada.";
            }
            else if (blocked.Any(x => x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc))
            {
                issueCode = "HORARIO_BLOQUEADO";
                issue = "Este horário está bloqueado na sua agenda.";
            }
            else if (occupied.Any(x => x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc) ||
                held.Any(x => x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc) ||
                proposed.Any(x => x.Start < endsAtUtc && x.End > startsAtUtc))
            {
                issueCode = "HORARIO_INDISPONIVEL";
                issue = "O profissional já está ocupado neste horário.";
            }
            else
            {
                var month = (date.Year, date.Month);
                usedByMonth.TryGetValue(month, out var used);
                if (!paid && used >= FreeMonthlyLimit)
                {
                    issueCode = "LIMITE_AGENDAMENTOS";
                    issue = "O plano gratuito permite 30 atendimentos particulares por mês.";
                }
                else
                {
                    usedByMonth[month] = used + 1;
                    proposed.Add((startsAtUtc, endsAtUtc));
                }
            }
            results.Add(new(index + 1, date, start, end, issueCode is null, issueCode, issue));
        }
        return new(results.All(x => x.CanCreate), results);
    }

    public async Task<PersonalSeriesCreatedDto> PersonalCreateSeriesAsync(Guid actor,
        PersonalSeriesInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var preview = await PersonalSeriesPreviewAsync(actor, input, ct);
            if (!preview.CanCreate)
                throw new BusinessException(409, "SERIE_REVISAR",
                    "A série mudou ou possui conflitos. Confira todas as datas antes de confirmar.");
            var service = await db.ContextServices.AsNoTracking().SingleAsync(x =>
                x.Id == input.ServiceId!.Value && x.PersonalOwnerId == actor, ct);
            var customerId = input.CustomerId ?? throw BusinessException.Invalid();
            var customer = await db.ContextCustomers.SingleAsync(x => x.Id == customerId &&
                x.PersonalOwnerId == actor, ct);
            var identityCustomerId = await CustomerIdentityResolver.ResolveAsync(db, customerId, actor, null, ct);
            if (identityCustomerId != customer.Id)
                customer = await db.ContextCustomers.SingleOrDefaultAsync(x =>
                    x.Id == identityCustomerId && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
            var seriesId = Guid.NewGuid();
            var bookings = new List<ContextBooking>(preview.Occurrences.Count);
            foreach (var occurrence in preview.Occurrences)
            {
                var slot = BookingSlotValidator.Validate(occurrence.Date, occurrence.StartTime,
                    service.DurationMinutes, agendaClock);
                await holds.EnsureAvailableAsync(actor, null, null, identityCustomerId,
                    slot.StartsAtUtc, slot.EndsAtUtc, null, ct);
                var booking = new ContextBooking
                {
                    PersonalOwnerId = actor,
                    ProfessionalId = actor,
                    CustomerId = identityCustomerId,
                    IdentityCustomerId = identityCustomerId,
                    ServiceId = service.Id,
                    ServiceName = service.Name,
                    DurationMinutes = service.DurationMinutes,
                    Price = service.Price,
                    Date = occurrence.Date,
                    StartTime = occurrence.StartTime,
                    EndTime = slot.End,
                    StartsAtUtc = slot.StartsAtUtc,
                    EndsAtUtc = slot.EndsAtUtc,
                    CreatedAtUtc = time.GetUtcNow().UtcDateTime,
                    SeriesId = seriesId,
                    SeriesIndex = occurrence.Index
                };
                db.ContextBookings.Add(booking);
                await financialSnapshots.CaptureAsync(actor, booking, null, ct);
                bookings.Add(booking);
                Audit(actor, "AgendamentoContextual.Criado", booking.Id);
            }
            Audit(actor, "SerieParticular.Criada", seriesId);
            notifications.SeriesCreated(seriesId, bookings, customer);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(seriesId, bookings.Select(x => Map(x, customer.Name)).ToArray());
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    public Task<ContextBookingDto> PersonalCancelAsync(Guid actor, Guid id, CancellationToken ct)
        => RunCancellationAsync(db, async () =>
        {
            var booking = await PersonalScheduled(actor, id, ct);
            await CustomerIdentityResolver.EnsureProjectionAsync(db, booking.CustomerId,
                booking.IdentityCustomerId, actor, null, ct);
            booking.Status = ContextBookingStatus.Cancelado;
            booking.CancelledAtUtc = time.GetUtcNow().UtcDateTime;
            var hours = await NoticeHours(actor, ct);
            booking.LateCancellation = booking.StartsAtUtc - booking.CancelledAtUtc.Value < TimeSpan.FromHours(hours);
            Audit(actor, "AgendamentoContextual.Cancelado", id);
            await holds.InvalidateForBookingAsync(id, ct);
            var customer = await db.ContextCustomers.SingleAsync(x => x.Id == booking.CustomerId &&
                x.PersonalOwnerId == actor, ct);
            await notifications.BookingCancelledAsync(booking, customer, ct);
            await SaveTransition(ct);
            return Map(booking, await CustomerName(booking.CustomerId, ct));
        }, ct);

    public Task<ContextBookingDto> PersonalFinishAsync(Guid actor, Guid id, ContextBookingStatus status, CancellationToken ct)
    {
        if (status is not (ContextBookingStatus.Concluido or ContextBookingStatus.NaoCompareceu))
            return Task.FromException<ContextBookingDto>(BusinessException.Invalid());
        return RunCancellationAsync(db, async () =>
        {
            var booking = await PersonalScheduled(actor, id, ct);
            await CustomerIdentityResolver.EnsureProjectionAsync(db, booking.CustomerId,
                booking.IdentityCustomerId, actor, null, ct);
            if (status == ContextBookingStatus.NaoCompareceu && booking.ArrivedAtUtc is not null)
                throw new BusinessException(409, "TRANSICAO_INVALIDA", "O cliente já chegou para este atendimento.");
            if (booking.StartsAtUtc > time.GetUtcNow().UtcDateTime && booking.ArrivedAtUtc is null)
                throw new BusinessException(409, "ATENDIMENTO_FUTURO", "O resultado só pode ser registrado após o início do atendimento.");
            booking.Status = status;
            Audit(actor, status == ContextBookingStatus.Concluido ? "AgendamentoContextual.Concluido" : "AgendamentoContextual.NaoCompareceu", id);
            await holds.InvalidateForBookingAsync(id, ct);
            await notifications.OutcomeRecordedAsync(id, ct);
            await SaveTransition(ct);
            return Map(booking, await CustomerName(booking.CustomerId, ct));
        }, ct);
    }

    public Task<ContextBookingDto> PersonalConfirmAsync(Guid actor, Guid id, CancellationToken ct)
        => RunCancellationAsync(db, async () =>
        {
            var booking = await PersonalScheduled(actor, id, ct);
            if (booking.ArrivedAtUtc is not null)
                throw new BusinessException(409, "TRANSICAO_INVALIDA", "O cliente já chegou para este atendimento.");
            if (booking.ConfirmedAtUtc is null)
            {
                booking.ConfirmedAtUtc = Truncate(time.GetUtcNow());
                Audit(actor, "AgendamentoContextual.Confirmado", id);
                await SaveTransition(ct);
            }
            return Map(booking, await CustomerName(booking.CustomerId, ct));
        }, ct);

    public Task<ContextBookingDto> PersonalArriveAsync(Guid actor, Guid id, CancellationToken ct)
        => RunCancellationAsync(db, async () =>
        {
            var booking = await PersonalScheduled(actor, id, ct);
            if (booking.ArrivedAtUtc is null)
            {
                if (booking.Date != DateOnly.FromDateTime(agendaClock.LocalNow))
                    throw new BusinessException(409, "CHEGADA_FORA_DO_DIA", "A chegada só pode ser marcada no dia do atendimento.");
                booking.ArrivedAtUtc = Truncate(time.GetUtcNow());
                Audit(actor, "AgendamentoContextual.ClienteChegou", id);
                await SaveTransition(ct);
            }
            return Map(booking, await CustomerName(booking.CustomerId, ct));
        }, ct);

    private async Task EnsurePersonalActor(Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.Forbidden();
    }

    private async Task EnsureQuota(Guid actor, DateOnly date, CancellationToken ct)
    {
        if (await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, actor, time.GetUtcNow().UtcDateTime, ct)) return;
        var first = new DateOnly(date.Year, date.Month, 1);
        var next = first.AddMonths(1);
        var used = await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == actor && x.Date >= first &&
            x.Date < next && x.Status != ContextBookingStatus.Cancelado, ct);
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

    internal static async Task<T> RunCancellationAsync<T>(AppDbContext db,
        Func<Task<T>> cancellation, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            var result = await cancellation();
            if (transaction is not null) await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    internal static BusinessException? DatabaseConflict(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                if (postgres.SqlState == PostgresErrorCodes.ExclusionViolation)
                    return new BusinessException(409, "HORARIO_INDISPONIVEL", "O profissional ou o espaço já está ocupado neste horário.");
                if (postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                    return new BusinessException(409, "CONCORRENCIA_REPETIR", "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
            }
        }
        return null;
    }

    private static DateTime Truncate(DateTimeOffset instant) =>
        new(instant.UtcTicks - instant.UtcTicks % 10, DateTimeKind.Utc);

    private static ContextBookingDto Map(ContextBooking booking, string customerName) =>
        new(booking.Id, booking.CustomerId, customerName, booking.ServiceId, booking.ServiceName,
            booking.DurationMinutes, booking.Price, booking.Date, booking.StartTime, booking.EndTime,
            booking.Status.ToString(), booking.LateCancellation, booking.SeriesId, booking.SeriesIndex,
            booking.Note, booking.ConfirmedAtUtc, booking.ArrivedAtUtc);
}
