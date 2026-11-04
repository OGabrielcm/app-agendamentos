using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CreateBookingChangeProposalInput([Required] DateOnly? Date,
    [Required] TimeOnly? StartTime);
public sealed record CreateCompanyBookingChangeProposalInput([Required] DateOnly? Date,
    [Required] TimeOnly? StartTime, Guid? ProfessionalId = null, Guid? SpaceId = null);
public sealed record BookingChangeProposalDto(Guid Id, Guid BookingId, DateOnly OriginalDate,
    TimeOnly OriginalStartTime, TimeOnly OriginalEndTime, DateOnly ProposedDate, TimeOnly ProposedStartTime,
    TimeOnly ProposedEndTime, DateTime ExpiresAtUtc, string Status,
    Guid OriginalProfessionalId, Guid? OriginalSpaceId, Guid ProfessionalId, Guid? SpaceId,
    string OriginalProfessionalName, string? OriginalSpaceName,
    string ProfessionalName, string? SpaceName);
public sealed record BookingProposalLookupDto(BookingChangeProposalDto? Proposal);

public sealed class BookingChangeProposalService(AppDbContext db, CompanyService companies,
    CustomerBookingLinkService links, NotificationPlanner notifications,
    BookingProposalHoldPolicy holds, MembershipExitPolicy exits, AgendaClock agendaClock,
    TimeProvider clock)
{
    public Task<BookingChangeProposalDto> CreatePersonalAsync(Guid actor, Guid bookingId,
        CreateBookingChangeProposalInput input, CancellationToken ct) =>
        CreateAsync(actor, null, bookingId, input.Date, input.StartTime, null, null, ct);

    public Task<BookingChangeProposalDto> CreateCompanyAsync(Guid actor, Guid companyId,
        Guid bookingId, CreateCompanyBookingChangeProposalInput input, CancellationToken ct) =>
        CreateAsync(actor, companyId, bookingId, input.Date, input.StartTime,
            input.ProfessionalId, input.SpaceId, ct);

    public Task<BookingProposalLookupDto> GetPersonalAsync(Guid actor, Guid bookingId,
        CancellationToken ct) => GetAsync(actor, null, bookingId, ct);

    public Task<BookingProposalLookupDto> GetCompanyAsync(Guid actor, Guid companyId,
        Guid bookingId, CancellationToken ct) => GetAsync(actor, companyId, bookingId, ct);

    public Task<BookingChangeProposalDto> RevokePersonalAsync(Guid actor, Guid bookingId,
        CancellationToken ct) => RevokeAsync(actor, null, bookingId, ct);

    public Task<BookingChangeProposalDto> RevokeCompanyAsync(Guid actor, Guid companyId,
        Guid bookingId, CancellationToken ct) => RevokeAsync(actor, companyId, bookingId, ct);

    private async Task<BookingChangeProposalDto> RevokeAsync(Guid actor, Guid? companyId,
        Guid bookingId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var booking = await db.ContextBookings.SingleOrDefaultAsync(x => x.Id == bookingId &&
                (companyId.HasValue ? x.CompanyId == companyId : x.PersonalOwnerId == actor), ct)
                ?? throw BusinessException.NotFound();
            await EnsureOperatorAsync(actor, companyId, booking, ct);
            var proposal = await ProposalsWithNames().SingleOrDefaultAsync(x =>
                x.BookingId == bookingId && x.Status == BookingProposalStatus.Pending, ct)
                ?? throw new BusinessException(409, "PROPOSTA_INDISPONIVEL",
                    "Não há proposta pendente para revogar.");
            await EnsureIdentityCurrentAsync(proposal, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            proposal.Status = BookingProposalStatus.Invalidated;
            proposal.DecidedAtUtc = now;
            await NotificationPlanner.CancelProposalNoticeAsync(db, proposal.Id, ct);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                EmpresaId = companyId,
                Action = "PropostaAtendimento.Revogada",
                ResourceId = proposal.Id,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(proposal, booking);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "A proposta mudou ao mesmo tempo. Consulte antes de tentar novamente.");
        }
    }

    public async Task<ContextBookingDto> ReschedulePersonalAsync(Guid actor, Guid bookingId,
        CreateBookingChangeProposalInput input, CancellationToken ct)
    {
        if (input.Date is not DateOnly date || input.StartTime is not TimeOnly start)
            throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var booking = await db.ContextBookings.Include(x => x.Customer)
                .SingleOrDefaultAsync(x => x.Id == bookingId && x.PersonalOwnerId == actor &&
                    x.CompanyId == null, ct) ?? throw BusinessException.NotFound();
            await EnsureIdentityCurrentAsync(booking, ct);
            await EnsureOperatorAsync(actor, null, booking, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            if (booking.Status != ContextBookingStatus.Agendado || booking.StartsAtUtc <= now)
                throw new BusinessException(409, "REMARCACAO_INDISPONIVEL",
                    "Somente um atendimento futuro agendado pode mudar de horário.");
            var slot = BookingSlotValidator.Validate(date, start, booking.DurationMinutes, agendaClock);
            if (slot.StartsAtUtc == booking.StartsAtUtc && slot.EndsAtUtc == booking.EndsAtUtc)
                throw new BusinessException(409, "SEM_ALTERACAO", "Escolha outro horário.");
            await EnsureSlotAllowedAsync(booking, booking.ProfessionalId, null, date, start, slot.End,
                slot.StartsAtUtc, slot.EndsAtUtc, ct);
            await holds.InvalidateForBookingAsync(booking.Id, ct);
            await holds.EnsureAvailableAsync(booking.ProfessionalId, null, null, booking.IdentityCustomerId,
                slot.StartsAtUtc, slot.EndsAtUtc, booking.Id, ct);
            booking.Date = date;
            booking.StartTime = start;
            booking.EndTime = slot.End;
            booking.StartsAtUtc = slot.StartsAtUtc;
            booking.EndsAtUtc = slot.EndsAtUtc;
            booking.CustomerLinkHash = null;
            booking.ConfirmedAtUtc = null;
            booking.ArrivedAtUtc = null;
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                Action = "AgendamentoContextual.Remarcado",
                ResourceId = booking.Id,
                OccurredAt = now
            });
            await notifications.BookingRescheduledAsync(booking, booking.Customer, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(booking.Id, booking.CustomerId, booking.Customer.Name, booking.ServiceId,
                booking.ServiceName, booking.DurationMinutes, booking.Price, booking.Date, booking.StartTime,
                booking.EndTime, booking.Status.ToString(), booking.LateCancellation, booking.SeriesId,
                booking.SeriesIndex, booking.Note, booking.ConfirmedAtUtc, booking.ArrivedAtUtc);
        }
        catch (Exception error) when (ContextBookingService.DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public Task<BookingChangeProposalDto> AcceptAsync(string token, CancellationToken ct) =>
        DecideAsync(token, true, ct);

    public Task<BookingChangeProposalDto> RejectAsync(string token, CancellationToken ct) =>
        DecideAsync(token, false, ct);

    private async Task<BookingChangeProposalDto> DecideAsync(string token, bool accept,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var booking = await links.ResolveAsync(token, ct);
            var proposal = await ProposalsWithNames().SingleOrDefaultAsync(x =>
                x.BookingId == booking.Id && x.Status == BookingProposalStatus.Pending, ct)
                ?? throw new BusinessException(409, "PROPOSTA_INDISPONIVEL",
                    "Não há proposta pendente para este atendimento.");
            await EnsureIdentityCurrentAsync(proposal, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            if (proposal.ExpiresAtUtc <= now || booking.Status != ContextBookingStatus.Agendado ||
                booking.StartsAtUtc <= now || proposal.OriginalStartsAtUtc != booking.StartsAtUtc ||
                proposal.OriginalEndsAtUtc != booking.EndsAtUtc)
                throw new BusinessException(409, "PROPOSTA_INDISPONIVEL",
                    "A proposta venceu ou o atendimento mudou. Consulte a situação atual.");
            if (accept)
            {
                await EnsurePersonalAccountEnabledAsync(booking, ct);
                await EnsureSlotAllowedAsync(booking, proposal.ProfessionalId, proposal.SpaceId,
                    proposal.Date, proposal.StartTime,
                    proposal.EndTime, proposal.StartsAtUtc, proposal.EndsAtUtc, ct);
                await holds.EnsureAvailableAsync(proposal.ProfessionalId, booking.CompanyId,
                    proposal.SpaceId, booking.IdentityCustomerId, proposal.StartsAtUtc, proposal.EndsAtUtc,
                    booking.Id, ct);
                var transferred = booking.ProfessionalId != proposal.ProfessionalId ||
                    booking.SpaceId != proposal.SpaceId;
                booking.Date = proposal.Date;
                booking.StartTime = proposal.StartTime;
                booking.EndTime = proposal.EndTime;
                booking.StartsAtUtc = proposal.StartsAtUtc;
                booking.EndsAtUtc = proposal.EndsAtUtc;
                booking.ProfessionalId = proposal.ProfessionalId;
                booking.SpaceId = proposal.SpaceId;
                booking.CustomerLinkHash = null;
                booking.ConfirmedAtUtc = null;
                booking.ArrivedAtUtc = null;
                proposal.Status = BookingProposalStatus.Accepted;
                db.AuditEvents.Add(new AuditEvent
                {
                    EmpresaId = booking.CompanyId,
                    Action = booking.CompanyId is null ? "AgendamentoContextual.Remarcado" :
                        transferred ? "AgendamentoEmpresa.Transferido" : "AgendamentoEmpresa.Remarcado",
                    ResourceId = booking.Id,
                    OccurredAt = now
                });
                if (transferred)
                    await notifications.BookingTransferredAsync(booking, booking.Customer,
                        proposal.Professional.Nome, proposal.Space?.Nome, ct);
                else
                    await notifications.BookingRescheduledAsync(booking, booking.Customer, ct);
            }
            else proposal.Status = BookingProposalStatus.Rejected;
            proposal.DecidedAtUtc = now;
            await NotificationPlanner.CancelProposalNoticeAsync(db, proposal.Id, ct);
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = booking.CompanyId,
                Action = accept ? "PropostaAtendimento.AceitaPeloCliente" :
                    "PropostaAtendimento.RecusadaPeloCliente",
                ResourceId = proposal.Id,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(proposal, booking);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "A proposta ou a agenda mudou ao mesmo tempo. Consulte antes de tentar novamente.");
        }
    }

    private async Task EnsurePersonalAccountEnabledAsync(ContextBooking booking, CancellationToken ct)
    {
        if (booking.PersonalOwnerId is Guid owner && !await db.Users.AnyAsync(x => x.Id == owner &&
            x.AccessEnabled && !x.PendingInvitation, ct))
            throw new BusinessException(409, "CONTA_INATIVA",
                "Este atendimento não pode ser alterado agora.");
    }

    private async Task<BookingProposalLookupDto> GetAsync(Guid actor, Guid? companyId,
        Guid bookingId, CancellationToken ct)
    {
        var booking = await db.ContextBookings.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == bookingId && (companyId.HasValue ? x.CompanyId == companyId :
                x.PersonalOwnerId == actor), ct) ?? throw BusinessException.NotFound();
        await EnsureOperatorAsync(actor, companyId, booking, ct);
        var proposal = await ProposalsWithNames().AsNoTracking()
            .Where(x => x.BookingId == bookingId)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);
        return new(proposal is null ? null : Map(proposal, booking));
    }

    private async Task<BookingChangeProposalDto> CreateAsync(Guid actor, Guid? companyId,
        Guid bookingId, DateOnly? requestedDate, TimeOnly? requestedStart,
        Guid? requestedProfessionalId, Guid? requestedSpaceId, CancellationToken ct)
    {
        if (requestedDate is not DateOnly date || requestedStart is not TimeOnly start ||
            requestedProfessionalId == Guid.Empty || requestedSpaceId == Guid.Empty)
            throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var prepared = await ValidateCreationAsync(actor, companyId, bookingId, date, start,
                requestedProfessionalId, requestedSpaceId, ct);
            var proposal = await CreateValidatedAsync(actor, companyId, prepared, ct);
            await tx.CommitAsync(ct);
            return proposal;
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "A agenda ou a proposta mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    internal sealed record PreparedProposal(ContextBooking Booking, Guid ProfessionalId,
        Guid? SpaceId, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime,
        DateTime StartsAtUtc, DateTime EndsAtUtc, DateTime ExpiresAtUtc);

    internal async Task<PreparedProposal> ValidateCreationAsync(Guid actor, Guid? companyId,
        Guid bookingId, DateOnly date, TimeOnly start, Guid? requestedProfessionalId,
        Guid? requestedSpaceId, CancellationToken ct)
    {
        var booking = await db.ContextBookings.Include(x => x.Customer)
            .SingleOrDefaultAsync(x => x.Id == bookingId &&
                (companyId.HasValue ? x.CompanyId == companyId : x.PersonalOwnerId == actor), ct)
            ?? throw BusinessException.NotFound();
        await EnsureIdentityCurrentAsync(booking, ct);
        await EnsureOperatorAsync(actor, companyId, booking, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (booking.Status != ContextBookingStatus.Agendado || booking.StartsAtUtc <= now)
            throw new BusinessException(409, "PROPOSTA_INDISPONIVEL",
                "Somente um atendimento futuro agendado pode receber proposta.");
        var professionalId = requestedProfessionalId ?? booking.ProfessionalId;
        var spaceId = requestedSpaceId ?? booking.SpaceId;
        if (companyId is Guid company &&
            (professionalId != booking.ProfessionalId || spaceId != booking.SpaceId) &&
            !await companies.HasPermissionAsync(actor, company, FuncoesEmpresa.AgendaGerir, ct))
            throw BusinessException.NotFound();
        var slot = BookingSlotValidator.Validate(date, start, booking.DurationMinutes, agendaClock);
        if (slot.StartsAtUtc == booking.StartsAtUtc && slot.EndsAtUtc == booking.EndsAtUtc &&
            professionalId == booking.ProfessionalId && spaceId == booking.SpaceId)
            throw new BusinessException(409, "SEM_ALTERACAO", "Escolha outro horário para propor.");
        var expires = new[] { now.AddHours(24), booking.StartsAtUtc, slot.StartsAtUtc }.Min();
        if (expires <= now)
            throw new BusinessException(409, "PROPOSTA_INDISPONIVEL",
                "Não há tempo para confirmar a alternativa antes do atendimento.");
        await EnsureSlotAllowedAsync(booking, professionalId, spaceId, date, start, slot.End,
            slot.StartsAtUtc, slot.EndsAtUtc, ct);
        if (await db.BookingChangeProposals.AnyAsync(x => x.BookingId == bookingId &&
            x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now, ct))
            throw new BusinessException(409, "PROPOSTA_PENDENTE",
                "Resolva a proposta atual antes de criar outra.");
        await holds.EnsureAvailableAsync(professionalId, booking.CompanyId,
            spaceId, booking.IdentityCustomerId, slot.StartsAtUtc, slot.EndsAtUtc, null, ct);
        return new(booking, professionalId, spaceId, date, start, slot.End,
            slot.StartsAtUtc, slot.EndsAtUtc, expires);
    }

    internal async Task<BookingChangeProposalDto> CreateValidatedAsync(Guid actor, Guid? companyId,
        PreparedProposal prepared, CancellationToken ct)
    {
        var booking = prepared.Booking;
        var now = clock.GetUtcNow().UtcDateTime;
        if (booking.StartsAtUtc <= now || prepared.StartsAtUtc <= now || prepared.ExpiresAtUtc <= now)
            throw new BusinessException(409, "PROPOSTA_INDISPONIVEL",
                "Não há tempo para confirmar a alternativa antes do atendimento.");
        await holds.ExpireForBookingOrSlotAsync(booking.Id, prepared.ProfessionalId,
            booking.CompanyId, prepared.SpaceId, booking.IdentityCustomerId, prepared.StartsAtUtc,
            prepared.EndsAtUtc, ct);
        await db.SaveChangesAsync(ct);
        if (await db.BookingChangeProposals.AnyAsync(x => x.BookingId == booking.Id &&
            x.Status == BookingProposalStatus.Pending, ct))
            throw new BusinessException(409, "PROPOSTA_PENDENTE",
                "Resolva a proposta atual antes de criar outra.");
        await holds.EnsureAvailableAsync(prepared.ProfessionalId, booking.CompanyId,
            prepared.SpaceId, booking.IdentityCustomerId, prepared.StartsAtUtc, prepared.EndsAtUtc, null, ct);
        var proposal = new BookingChangeProposal
        {
            BookingId = booking.Id,
            PersonalOwnerId = booking.PersonalOwnerId,
            CompanyId = booking.CompanyId,
            CustomerId = booking.CustomerId,
            IdentityCustomerId = booking.IdentityCustomerId,
            ProfessionalId = prepared.ProfessionalId,
            Professional = await db.Users.SingleAsync(x => x.Id == prepared.ProfessionalId, ct),
            SpaceId = prepared.SpaceId,
            Space = prepared.SpaceId is Guid targetSpaceId
                ? await db.EspacosEmpresa.SingleAsync(x => x.Id == targetSpaceId, ct) : null,
            OriginalProfessionalId = booking.ProfessionalId,
            OriginalSpaceId = booking.SpaceId,
            Date = prepared.Date,
            StartTime = prepared.StartTime,
            EndTime = prepared.EndTime,
            StartsAtUtc = prepared.StartsAtUtc,
            EndsAtUtc = prepared.EndsAtUtc,
            OriginalDate = booking.Date,
            OriginalStartTime = booking.StartTime,
            OriginalEndTime = booking.EndTime,
            OriginalStartsAtUtc = booking.StartsAtUtc,
            OriginalEndsAtUtc = booking.EndsAtUtc,
            ExpiresAtUtc = prepared.ExpiresAtUtc,
            CreatedAtUtc = now
        };
        db.BookingChangeProposals.Add(proposal);
        notifications.BookingChangeProposed(proposal, booking, booking.Customer);
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = companyId,
            Action = "PropostaAtendimento.Criada",
            ResourceId = proposal.Id,
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        proposal = await ProposalsWithNames().SingleAsync(x => x.Id == proposal.Id, ct);
        return Map(proposal, booking);
    }

    private async Task EnsureOperatorAsync(Guid actor, Guid? companyId,
        ContextBooking booking, CancellationToken ct)
    {
        if (companyId is not Guid company)
        {
            if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled &&
                !x.PendingInvitation, ct)) throw BusinessException.NotFound();
            return;
        }
        await companies.GetAsync(actor, company, ct);
        if (await companies.HasPermissionAsync(actor, company, FuncoesEmpresa.AgendaGerir, ct)) return;
        if (actor == booking.ProfessionalId && await db.VinculosEmpresa.AnyAsync(x =>
            x.EmpresaId == company && x.UsuarioId == actor &&
            x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct)) return;
        throw BusinessException.NotFound();
    }

    private async Task EnsureSlotAllowedAsync(ContextBooking booking, Guid professionalId,
        Guid? spaceId, DateOnly date,
        TimeOnly start, TimeOnly end, DateTime startsAtUtc, DateTime endsAtUtc,
        CancellationToken ct)
    {
        if (booking.CompanyId is Guid companyId)
        {
            await exits.EnsureCanBookAsync(companyId, professionalId, date, ct);
            if (professionalId != booking.ProfessionalId)
            {
                var company = await db.Empresas.AsNoTracking().SingleAsync(x => x.Id == companyId, ct);
                var service = await db.ContextServices.AsNoTracking().SingleAsync(x => x.Id == booking.ServiceId, ct);
                if (company.ModoCatalogo != ModoCatalogo.Centralizado ||
                    !service.Active || service.CompanyId != companyId ||
                    service.ProfessionalOwnerId is not null)
                    throw new BusinessException(409, "TRANSFERENCIA_SERVICO_INCOMPATIVEL",
                        "A transferência exige serviço ativo do catálogo centralizado.");
            }
            if (!await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId &&
                x.UsuarioId == professionalId && x.Papel == PapelVinculo.Profissional &&
                x.Estado == EstadoVinculo.Ativo && x.Usuario.AccessEnabled &&
                !x.Usuario.PendingInvitation && x.AcceptedInvitationId != null &&
                db.ContractedPeriods.Any(p => p.InvitationId == x.AcceptedInvitationId &&
                    p.Invitation.Status == InvitationStatus.Accepted &&
                    p.SpaceId == spaceId && p.Space.Ativo &&
                    p.DayOfWeek == (int)date.DayOfWeek &&
                    p.StartsAt <= start && p.EndsAt >= end), ct))
                throw new BusinessException(409, "FORA_DO_ACORDO",
                    "A alternativa precisa permanecer no período e espaço contratados.");
        }
        else
        {
            if (professionalId != booking.ProfessionalId || spaceId is not null)
                throw BusinessException.Invalid();
            if ((booking.Date.Year != date.Year || booking.Date.Month != date.Month) &&
                !await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, booking.PersonalOwnerId!.Value, clock.GetUtcNow().UtcDateTime, ct))
            {
                var month = new DateOnly(date.Year, date.Month, 1);
                var next = month.AddMonths(1);
                if (await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == booking.PersonalOwnerId &&
                    x.Date >= month && x.Date < next && x.Status != ContextBookingStatus.Cancelado, ct) >= PlanEntitlementService.FreeMonthlyBookingLimit)
                    throw new BusinessException(409, "LIMITE_AGENDAMENTOS",
                        "O plano gratuito permite 30 atendimentos particulares por mês.");
            }
            if (await db.ContractedPeriods.AnyAsync(x => x.Invitation.InviteeId == booking.ProfessionalId &&
                x.Invitation.Status == InvitationStatus.Accepted &&
                x.DayOfWeek == (int)date.DayOfWeek &&
                db.VinculosEmpresa.Any(v => v.AcceptedInvitationId == x.InvitationId &&
                    v.Estado == EstadoVinculo.Ativo) &&
                x.StartsAt < end && x.EndsAt > start, ct))
                throw new BusinessException(409, "HORARIO_CONTRATADO",
                    "Este horário está reservado para uma empresa vinculada.");
        }
        if (await db.ContextBookings.AnyAsync(x => x.Id != booking.Id &&
            x.Status != ContextBookingStatus.Cancelado &&
            x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc &&
            (x.ProfessionalId == professionalId ||
                booking.CompanyId != null && x.CompanyId == booking.CompanyId &&
                (x.SpaceId == spaceId || x.IdentityCustomerId == booking.IdentityCustomerId)), ct))
            throw new BusinessException(409, "HORARIO_INDISPONIVEL",
                "O profissional, espaço ou cliente já está ocupado na alternativa.");
    }

    private static BookingChangeProposalDto Map(BookingChangeProposal proposal, ContextBooking booking) =>
        new(proposal.Id, booking.Id, proposal.OriginalDate, proposal.OriginalStartTime,
            proposal.OriginalEndTime, proposal.Date,
            proposal.StartTime, proposal.EndTime, proposal.ExpiresAtUtc, proposal.Status.ToString(),
            proposal.OriginalProfessionalId, proposal.OriginalSpaceId,
            proposal.ProfessionalId, proposal.SpaceId,
            proposal.OriginalProfessional.Nome, proposal.OriginalSpace?.Nome,
            proposal.Professional.Nome, proposal.Space?.Nome);

    private async Task EnsureIdentityCurrentAsync(BookingChangeProposal proposal, CancellationToken ct)
    {
        await CustomerIdentityResolver.EnsureProjectionAsync(db, proposal.CustomerId,
            proposal.IdentityCustomerId, proposal.PersonalOwnerId, proposal.CompanyId, ct);
    }

    private async Task EnsureIdentityCurrentAsync(ContextBooking booking, CancellationToken ct)
    {
        await CustomerIdentityResolver.EnsureProjectionAsync(db, booking.CustomerId,
            booking.IdentityCustomerId, booking.PersonalOwnerId, booking.CompanyId, ct);
    }

    private IQueryable<BookingChangeProposal> ProposalsWithNames() =>
        db.BookingChangeProposals.Include(x => x.OriginalProfessional)
            .Include(x => x.OriginalSpace).Include(x => x.Professional)
            .Include(x => x.Space);

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException) return true;
            if (current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or
                PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.UniqueViolation) return true;
        }
        return false;
    }
}
