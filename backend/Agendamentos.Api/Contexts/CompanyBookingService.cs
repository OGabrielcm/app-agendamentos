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

public sealed record CreateCompanyBookingInput([Required] Guid? CustomerId, [Required] Guid? ServiceId,
    [Required] Guid? ProfessionalId, [Required] Guid? SpaceId, [Required] DateOnly? Date,
    [Required] TimeOnly? StartTime, bool ConfirmSimultaneous = false);
public sealed record CompanySeriesOccurrenceInput([Required] DateOnly? Date,
    [Required] TimeOnly? StartTime, bool ConfirmSimultaneous = false);
public sealed record CompanySeriesInput([Required] Guid? CustomerId, [Required] Guid? ServiceId,
    [Required] Guid? ProfessionalId, [Required] Guid? SpaceId,
    [Required] IReadOnlyList<CompanySeriesOccurrenceInput>? Occurrences);
public sealed record CompanySeriesOccurrencePreviewDto(int Index, DateOnly Date,
    TimeOnly StartTime, TimeOnly? EndTime, bool CanCreate, string? IssueCode,
    string? Issue, bool CustomerOverlapApproved);
public sealed record CompanySeriesPreviewDto(bool CanCreate,
    IReadOnlyList<CompanySeriesOccurrencePreviewDto> Occurrences);
public sealed record CompanySeriesCreatedDto(Guid SeriesId, IReadOnlyList<CompanyBookingDto> Bookings);
public sealed record CompanyBookingDto(Guid Id, Guid CompanyId, Guid ProfessionalId, Guid SpaceId,
    string ProfessionalName, string SpaceName, Guid CustomerId, string CustomerName,
    Guid ServiceId, string ServiceName, int DurationMinutes,
    decimal Price, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string Status,
    bool? LateCancellation, bool CustomerOverlapApproved, bool CanManage,
    Guid? SeriesId, int? SeriesIndex, bool CancelledByCustomer, string? CancellationNote,
    bool CanReadFinancialSnapshot = false);
public sealed record CompanyPeriodOptionDto(Guid SpaceId, string SpaceName,
    TimeOnly StartsAt, TimeOnly EndsAt);
public sealed record CompanyProfessionalOptionDto(Guid Id, string Name,
    IReadOnlyList<CompanyPeriodOptionDto> Periods);
public sealed record CompanyBookingOptionsDto(bool CanCreate, bool SubscriptionActive,
    IReadOnlyList<CompanyProfessionalOptionDto> Professionals, bool PilotActive = false,
    bool? EffectiveOperationEnabled = null)
{
    public bool OperationEnabled => EffectiveOperationEnabled ?? CompanyAccess.Enabled(SubscriptionActive, PilotActive);
}

public sealed class CompanyBookingService(AppDbContext db, CompanyService companies,
    AgendaClock agendaClock, NotificationPlanner notifications,
    BookingProposalHoldPolicy holds, MembershipExitPolicy exits, TimeProvider clock,
    BookingFinancialSnapshotService financialSnapshots)
{
    public async Task<CompanyBookingOptionsDto> OptionsAsync(Guid actor, Guid companyId,
        DateOnly date, CancellationToken ct)
    {
        if (date == default) throw BusinessException.Invalid();
        var company = await companies.GetAsync(actor, companyId, ct);
        var canManageAny = await companies.HasPermissionAsync(actor, companyId,
            FuncoesEmpresa.AgendaGerir, ct);
        var blocked = await exits.BlockedProfessionalsAsync(companyId, date, ct);
        var professionals = await db.VinculosEmpresa.AsNoTracking()
            .Where(x => x.EmpresaId == companyId && x.Papel == PapelVinculo.Profissional &&
                x.Estado == EstadoVinculo.Ativo && x.AcceptedInvitationId != null &&
                x.Usuario.AccessEnabled && !x.Usuario.PendingInvitation &&
                (canManageAny || x.UsuarioId == actor) && !blocked.Contains(x.UsuarioId))
            .Select(x => new { x.UsuarioId, Name = x.Usuario.Nome, x.AcceptedInvitationId })
            .OrderBy(x => x.Name).ThenBy(x => x.UsuarioId).ToListAsync(ct);
        var invitationIds = professionals.Select(x => x.AcceptedInvitationId!.Value).ToArray();
        var periods = await db.ContractedPeriods.AsNoTracking()
            .Where(x => invitationIds.Contains(x.InvitationId) &&
                x.DayOfWeek == (int)date.DayOfWeek &&
                x.Invitation.CompanyId == companyId &&
                x.Invitation.Status == InvitationStatus.Accepted &&
                x.Space.EmpresaId == companyId && x.Space.Ativo)
            .Select(x => new
            {
                x.InvitationId,
                x.Invitation.InviteeId,
                x.SpaceId,
                SpaceName = x.Space.Nome,
                x.StartsAt,
                x.EndsAt
            })
            .OrderBy(x => x.StartsAt).ThenBy(x => x.SpaceName).ToListAsync(ct);
        var options = professionals.Select(professional => new CompanyProfessionalOptionDto(
            professional.UsuarioId, professional.Name,
            periods.Where(period => period.InvitationId == professional.AcceptedInvitationId &&
                period.InviteeId == professional.UsuarioId)
                .Select(period => new CompanyPeriodOptionDto(period.SpaceId, period.SpaceName,
                    period.StartsAt, period.EndsAt)).ToArray()))
            .Where(professional => professional.Periods.Count > 0).ToArray();
        return new(company.OperacaoHabilitada && options.Length > 0, company.AssinaturaAtiva, options, company.PilotoAtivo,
            company.OperacaoHabilitada);
    }

    public async Task<IReadOnlyList<CompanyBookingDto>> ListAsync(Guid actor, Guid companyId,
        DateOnly from, DateOnly to, Guid? professionalId, Guid? spaceId, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 31) throw BusinessException.Invalid();
        await companies.GetAsync(actor, companyId, ct);
        var canManageAny = await companies.HasPermissionAsync(actor, companyId,
            FuncoesEmpresa.AgendaGerir, ct);
        var seeAll = canManageAny || await companies.HasPermissionAsync(actor, companyId,
            FuncoesEmpresa.AgendaCompletaLer, ct);
        if (!seeAll && professionalId.HasValue && professionalId.Value != actor)
            throw BusinessException.NotFound();
        var query = db.ContextBookings.AsNoTracking().Where(x => x.CompanyId == companyId &&
            x.Date >= from && x.Date <= to && (seeAll || x.ProfessionalId == actor));
        if (professionalId.HasValue) query = query.Where(x => x.ProfessionalId == professionalId.Value);
        if (spaceId.HasValue) query = query.Where(x => x.SpaceId == spaceId.Value);
        return await Select(query.OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id),
            actor, canManageAny)
            .ToListAsync(ct);
    }

    public async Task<CompanyBookingDto> GetAsync(Guid actor, Guid companyId, Guid id, CancellationToken ct)
    {
        await companies.GetAsync(actor, companyId, ct);
        var canManageAny = await companies.HasPermissionAsync(actor, companyId,
            FuncoesEmpresa.AgendaGerir, ct);
        var seeAll = canManageAny || await companies.HasPermissionAsync(actor, companyId,
            FuncoesEmpresa.AgendaCompletaLer, ct);
        return await Select(db.ContextBookings.AsNoTracking().Where(x => x.Id == id &&
            x.CompanyId == companyId && (seeAll || x.ProfessionalId == actor)), actor, canManageAny)
            .SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
    }

    public async Task<CompanyBookingDto> CreateAsync(Guid actor, Guid companyId,
        CreateCompanyBookingInput input, CancellationToken ct)
    {
        if (input.CustomerId is not Guid customerId || input.ServiceId is not Guid serviceId ||
            input.ProfessionalId is not Guid professionalId || input.SpaceId is not Guid spaceId ||
            input.Date is not DateOnly date || input.StartTime is not TimeOnly start)
            throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var company = await Company(actor, companyId, true, ct);
            await EnsureCanManage(actor, companyId, professionalId, ct);
            var membership = await ProfessionalMembership(companyId, professionalId, ct);
            var customer = await Customer(actor, companyId, customerId, ct);
            var identityCustomerId = customer.Id;
            var service = await Service(company, serviceId, professionalId, ct);
            var slot = BookingSlotValidator.Validate(date, start, service.DurationMinutes, agendaClock);
            await exits.EnsureCanBookAsync(companyId, professionalId, date, ct);
            await EnsureContractedPeriod(membership, companyId, spaceId, date, start, slot.End, ct);
            var exception = await CustomerOverlap(company, identityCustomerId, slot.StartsAtUtc,
                slot.EndsAtUtc, input.ConfirmSimultaneous, ct);
            await holds.EnsureAvailableAsync(professionalId, companyId, spaceId, identityCustomerId,
                slot.StartsAtUtc, slot.EndsAtUtc, null, ct);
            var booking = new ContextBooking
            {
                CompanyId = companyId,
                ProfessionalId = professionalId,
                SpaceId = spaceId,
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
                CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
                AllowCustomerOverlap = exception
            };
            db.ContextBookings.Add(booking);
            await financialSnapshots.CaptureAsync(actor, booking, membership, ct);
            Audit(actor, companyId, exception ? "AgendamentoEmpresa.SimultaneidadeConfirmada" :
                "AgendamentoEmpresa.Criado", booking.Id);
            notifications.BookingCreated(booking, customer);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return await GetAsync(actor, companyId, booking.Id, ct);
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    public async Task<CompanySeriesPreviewDto> SeriesPreviewAsync(Guid actor, Guid companyId,
        CompanySeriesInput input, CancellationToken ct)
    {
        if (input.CustomerId is not Guid customerId || input.ServiceId is not Guid serviceId ||
            input.ProfessionalId is not Guid professionalId || input.SpaceId is not Guid spaceId ||
            input.Occurrences is not { Count: >= 1 and <= 120 } occurrences ||
            occurrences.Any(x => x is null || x.Date is null || x.StartTime is null))
            throw BusinessException.Invalid();

        var company = await Company(actor, companyId, true, ct);
        await EnsureCanManage(actor, companyId, professionalId, ct);
        var membership = await ProfessionalMembership(companyId, professionalId, ct);
        var exitDate = await exits.ApprovedExitDateAsync(companyId, professionalId, ct);
        var customer = await Customer(actor, companyId, customerId, ct);
        var identityCustomerId = customer.Id;
        var service = await Service(company, serviceId, professionalId, ct);
        if (!await db.EspacosEmpresa.AsNoTracking().AnyAsync(x => x.Id == spaceId &&
            x.EmpresaId == companyId && x.Ativo, ct))
            throw BusinessException.NotFound();

        var firstDate = occurrences.Min(x => x.Date!.Value);
        var lastDate = occurrences.Max(x => x.Date!.Value);
        var periods = membership.AcceptedInvitationId is Guid invitationId
            ? await db.ContractedPeriods.AsNoTracking()
                .Where(x => x.InvitationId == invitationId && x.SpaceId == spaceId &&
                    x.Invitation.Status == InvitationStatus.Accepted)
                .Select(x => new { x.DayOfWeek, x.StartsAt, x.EndsAt }).ToListAsync(ct)
            : [];
        var occupied = await db.ContextBookings.AsNoTracking()
            .Where(x => x.Date >= firstDate && x.Date <= lastDate &&
                x.Status != ContextBookingStatus.Cancelado &&
                (x.ProfessionalId == professionalId ||
                    x.CompanyId == companyId && (x.SpaceId == spaceId || x.IdentityCustomerId == identityCustomerId)))
            .Select(x => new
            {
                x.ProfessionalId,
                x.CompanyId,
                x.SpaceId,
                x.CustomerId,
                x.IdentityCustomerId,
                x.StartsAtUtc,
                x.EndsAtUtc
            }).ToListAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var held = await db.BookingChangeProposals.AsNoTracking()
            .Where(x => x.Date >= firstDate && x.Date <= lastDate &&
                x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now &&
                (x.ProfessionalId == professionalId || x.CompanyId == companyId &&
                    (x.SpaceId == spaceId || x.IdentityCustomerId == identityCustomerId)))
            .Select(x => new
            {
                x.ProfessionalId,
                x.CompanyId,
                x.SpaceId,
                x.CustomerId,
                x.IdentityCustomerId,
                x.StartsAtUtc,
                x.EndsAtUtc
            }).ToListAsync(ct);
        var proposed = new List<(DateTime Start, DateTime End)>();
        var results = new List<CompanySeriesOccurrencePreviewDto>(occurrences.Count);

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
                results.Add(new(index + 1, date, start, null, false, error.Code,
                    error.Message, false));
                continue;
            }

            string? issueCode = null;
            string? issue = null;
            var approvedOverlap = false;
            if (exitDate is DateOnly approvedExit && date >= approvedExit)
            {
                issueCode = "SAIDA_APROVADA";
                issue = "A saída deste profissional já foi aprovada para esta data.";
            }
            else if (!periods.Any(x => x.DayOfWeek == (int)date.DayOfWeek &&
                x.StartsAt <= start && x.EndsAt >= end))
            {
                issueCode = "FORA_DO_ACORDO";
                issue = "Este horário não pertence ao espaço e período combinados.";
            }
            else if (occupied.Any(x => x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc &&
                (x.ProfessionalId == professionalId ||
                    x.CompanyId == companyId && x.SpaceId == spaceId)) ||
                held.Any(x => x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc &&
                    (x.ProfessionalId == professionalId ||
                        x.CompanyId == companyId && x.SpaceId == spaceId)) ||
                proposed.Any(x => x.Start < endsAtUtc && x.End > startsAtUtc))
            {
                issueCode = "HORARIO_INDISPONIVEL";
                issue = "O profissional ou espaço já está ocupado neste horário.";
            }
            else if (held.Any(x => x.CompanyId == companyId && x.IdentityCustomerId == identityCustomerId &&
                x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc))
            {
                issueCode = "HORARIO_EM_PROPOSTA";
                issue = "Este cliente possui uma proposta pendente neste horário.";
            }
            else if (occupied.Any(x => x.CompanyId == companyId && x.IdentityCustomerId == identityCustomerId &&
                x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc))
            {
                if (!company.AllowCustomerOverlap || !occurrences[index].ConfirmSimultaneous)
                {
                    issueCode = "CLIENTE_OCUPADO";
                    issue = company.AllowCustomerOverlap
                        ? "Este cliente já tem atendimento no horário. Confirme a exceção somente após falar com ele."
                        : "Este cliente já tem atendimento no horário.";
                }
                else approvedOverlap = true;
            }
            if (issueCode is null) proposed.Add((startsAtUtc, endsAtUtc));
            results.Add(new(index + 1, date, start, end, issueCode is null,
                issueCode, issue, approvedOverlap));
        }
        return new(results.All(x => x.CanCreate), results);
    }

    public async Task<CompanySeriesCreatedDto> CreateSeriesAsync(Guid actor, Guid companyId,
        CompanySeriesInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var preview = await SeriesPreviewAsync(actor, companyId, input, ct);
            if (!preview.CanCreate)
                throw new BusinessException(409, "SERIE_REVISAR",
                    "A série mudou ou possui conflitos. Confira todas as datas antes de confirmar.");
            var service = await db.ContextServices.AsNoTracking().SingleAsync(x =>
                x.Id == input.ServiceId!.Value && x.CompanyId == companyId, ct);
            var requestedCustomerId = input.CustomerId ?? throw BusinessException.Invalid();
            var identityCustomerId = await CustomerIdentityResolver.ResolveAsync(db, requestedCustomerId, null, companyId, ct);
            var customer = await db.ContextCustomers.SingleAsync(x =>
                x.Id == identityCustomerId && x.CompanyId == companyId, ct);
            var seriesId = Guid.NewGuid();
            var membership = await ProfessionalMembership(companyId, input.ProfessionalId!.Value, ct);
            var created = new List<ContextBooking>(preview.Occurrences.Count);
            foreach (var occurrence in preview.Occurrences)
            {
                var slot = BookingSlotValidator.Validate(occurrence.Date, occurrence.StartTime,
                    service.DurationMinutes, agendaClock);
                await holds.EnsureAvailableAsync(input.ProfessionalId!.Value, companyId,
                    input.SpaceId!.Value, identityCustomerId, slot.StartsAtUtc,
                    slot.EndsAtUtc, null, ct);
                var booking = new ContextBooking
                {
                    CompanyId = companyId,
                    ProfessionalId = input.ProfessionalId!.Value,
                    SpaceId = input.SpaceId!.Value,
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
                    CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
                    AllowCustomerOverlap = occurrence.CustomerOverlapApproved,
                    SeriesId = seriesId,
                    SeriesIndex = occurrence.Index
                };
                db.ContextBookings.Add(booking);
                await financialSnapshots.CaptureAsync(actor, booking, membership, ct);
                created.Add(booking);
                Audit(actor, companyId, occurrence.CustomerOverlapApproved ?
                    "AgendamentoEmpresa.SimultaneidadeConfirmada" : "AgendamentoEmpresa.Criado",
                    booking.Id);
            }
            Audit(actor, companyId, "SerieEmpresa.Criada", seriesId);
            notifications.SeriesCreated(seriesId, created, customer);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var canManageAny = await companies.HasPermissionAsync(actor, companyId,
                FuncoesEmpresa.AgendaGerir, ct);
            var bookings = await Select(db.ContextBookings.AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.SeriesId == seriesId)
                .OrderBy(x => x.SeriesIndex), actor, canManageAny).ToListAsync(ct);
            return new(seriesId, bookings);
        }
        catch (Exception error) when (DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    public Task<CompanyBookingDto> CancelAsync(Guid actor, Guid companyId, Guid id, CancellationToken ct)
        => ContextBookingService.RunCancellationAsync(db, async () =>
        {
            var company = await Company(actor, companyId, false, ct);
            var booking = await Scheduled(companyId, id, ct);
            await EnsureCanManage(actor, companyId, booking.ProfessionalId, ct);
            await CustomerIdentityResolver.EnsureProjectionAsync(db, booking.CustomerId,
                booking.IdentityCustomerId, null, companyId, ct);
            booking.Status = ContextBookingStatus.Cancelado;
            booking.CancelledAtUtc = clock.GetUtcNow().UtcDateTime;
            booking.LateCancellation = booking.StartsAtUtc - booking.CancelledAtUtc.Value <
                TimeSpan.FromHours(company.CancellationNoticeHours);
            Audit(actor, companyId, "AgendamentoEmpresa.Cancelado", id);
            await holds.InvalidateForBookingAsync(id, ct);
            var customer = await db.ContextCustomers.SingleAsync(x => x.Id == booking.CustomerId &&
                x.CompanyId == companyId, ct);
            await notifications.BookingCancelledAsync(booking, customer, ct);
            await SaveTransition(ct);
            return await GetAsync(actor, companyId, id, ct);
        }, ct);

    public Task<CompanyBookingDto> FinishAsync(Guid actor, Guid companyId, Guid id,
        ContextBookingStatus status, CancellationToken ct)
    {
        if (status is not (ContextBookingStatus.Concluido or ContextBookingStatus.NaoCompareceu))
            return Task.FromException<CompanyBookingDto>(BusinessException.Invalid());
        return ContextBookingService.RunCancellationAsync(db, async () =>
        {
            await Company(actor, companyId, false, ct);
            var booking = await Scheduled(companyId, id, ct);
            await EnsureCanManage(actor, companyId, booking.ProfessionalId, ct);
            await CustomerIdentityResolver.EnsureProjectionAsync(db, booking.CustomerId,
                booking.IdentityCustomerId, null, companyId, ct);
            if (booking.StartsAtUtc > clock.GetUtcNow().UtcDateTime)
                throw new BusinessException(409, "ATENDIMENTO_FUTURO", "O resultado só pode ser registrado após o início do atendimento.");
            booking.Status = status;
            Audit(actor, companyId, status == ContextBookingStatus.Concluido ?
                "AgendamentoEmpresa.Concluido" : "AgendamentoEmpresa.NaoCompareceu", id);
            await holds.InvalidateForBookingAsync(id, ct);
            await notifications.OutcomeRecordedAsync(id, ct);
            await SaveTransition(ct);
            return await GetAsync(actor, companyId, id, ct);
        }, ct);
    }

    private async Task<Empresa> Company(Guid actor, Guid companyId, bool requireSubscription, CancellationToken ct)
    {
        await companies.GetAsync(actor, companyId, ct);
        var company = await db.Empresas.SingleAsync(x => x.Id == companyId, ct);
        if (requireSubscription && !await PlanEntitlementPolicy.CompanyOperationEnabledAsync(db, company, clock.GetUtcNow().UtcDateTime, ct))
            throw new BusinessException(409, "ASSINATURA_INATIVA", "A empresa precisa de assinatura ou piloto ativo para agendar.");
        return company;
    }

    internal async Task EnsureCanManage(Guid actor, Guid companyId, Guid professionalId, CancellationToken ct)
    {
        if (await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct)) return;
        if (actor == professionalId && await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId &&
            x.UsuarioId == actor && x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct))
            return;
        throw BusinessException.NotFound();
    }

    private async Task<VinculoEmpresa> ProfessionalMembership(Guid companyId, Guid professionalId,
        CancellationToken ct) =>
        await db.VinculosEmpresa.SingleOrDefaultAsync(x => x.EmpresaId == companyId &&
            x.UsuarioId == professionalId && x.Papel == PapelVinculo.Profissional &&
            x.Estado == EstadoVinculo.Ativo && x.Usuario.AccessEnabled && !x.Usuario.PendingInvitation, ct)
            ?? throw new BusinessException(409, "PROFISSIONAL_INDISPONIVEL", "O profissional não possui vínculo ativo disponível.");

    private async Task<ContextCustomer> Customer(Guid actor, Guid companyId, Guid customerId, CancellationToken ct)
    {
        var requested = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == customerId &&
            x.CompanyId == companyId, ct) ?? throw BusinessException.NotFound();
        var identityCustomerId = await CustomerIdentityResolver.ResolveAsync(db, requested.Id, null, companyId, ct);
        var customer = identityCustomerId == requested.Id ? requested : await db.ContextCustomers.SingleOrDefaultAsync(x =>
            x.Id == identityCustomerId && x.CompanyId == companyId, ct) ?? throw BusinessException.NotFound();
        if (!customer.Active)
            throw new BusinessException(409, "CADASTRO_INATIVO", "O cliente precisa estar ativo.");
        if (!await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct) &&
            customer.RegisteredById != actor &&
            !await db.ContextBookings.AnyAsync(x => x.CompanyId == companyId && x.IdentityCustomerId == identityCustomerId &&
                x.ProfessionalId == actor, ct))
            throw BusinessException.NotFound();
        return customer;
    }

    private async Task<ContextService> Service(Empresa company, Guid serviceId, Guid professionalId,
        CancellationToken ct)
    {
        var service = await db.ContextServices.SingleOrDefaultAsync(x => x.Id == serviceId &&
            x.CompanyId == company.Id, ct) ?? throw BusinessException.NotFound();
        if (!service.Active || company.ModoCatalogo == ModoCatalogo.Centralizado &&
            service.ProfessionalOwnerId != null || company.ModoCatalogo == ModoCatalogo.PorProfissional &&
            service.ProfessionalOwnerId != professionalId)
            throw new BusinessException(409, "SERVICO_INDISPONIVEL", "Este serviço não está disponível para o profissional.");
        return service;
    }

    private async Task EnsureContractedPeriod(VinculoEmpresa membership, Guid companyId, Guid spaceId,
        DateOnly date, TimeOnly start, TimeOnly end, CancellationToken ct)
    {
        if (!await db.EspacosEmpresa.AnyAsync(x => x.Id == spaceId && x.EmpresaId == companyId && x.Ativo, ct))
            throw BusinessException.NotFound();
        var day = (int)date.DayOfWeek;
        if (membership.AcceptedInvitationId is not Guid invitationId ||
            !await db.ContractedPeriods.AnyAsync(x => x.InvitationId == invitationId &&
                x.Invitation.Status == InvitationStatus.Accepted && x.SpaceId == spaceId &&
                x.DayOfWeek == day && x.StartsAt <= start && x.EndsAt >= end, ct))
            throw new BusinessException(409, "FORA_DO_ACORDO", "O atendimento precisa estar dentro do horário e espaço contratados.");
    }

    internal async Task<bool> CustomerOverlap(Empresa company, Guid customerId,
        DateTime start, DateTime end, bool confirmed, CancellationToken ct)
    {
        var overlap = await db.ContextBookings.AnyAsync(x => x.CompanyId == company.Id &&
            x.IdentityCustomerId == customerId && x.Status != ContextBookingStatus.Cancelado &&
            x.StartsAtUtc < end && x.EndsAtUtc > start, ct);
        if (overlap && (!company.AllowCustomerOverlap || !confirmed))
            throw new BusinessException(409, "CLIENTE_OCUPADO", "Este cliente já tem atendimento no horário. Confirme a exceção se a empresa permitir.");
        return overlap;
    }

    private async Task<ContextBooking> Scheduled(Guid companyId, Guid id, CancellationToken ct)
    {
        var booking = await db.ContextBookings.SingleOrDefaultAsync(x => x.CompanyId == companyId &&
            x.Id == id, ct) ?? throw BusinessException.NotFound();
        if (booking.Status != ContextBookingStatus.Agendado)
            throw new BusinessException(409, "TRANSICAO_INVALIDA", "Este atendimento não está mais agendado.");
        return booking;
    }

    private async Task SaveTransition(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw Concurrent(); }
    }

    private void Audit(Guid actor, Guid companyId, string action, Guid resourceId) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = companyId,
            Action = action,
            ResourceId = resourceId,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });

    private IQueryable<CompanyBookingDto> Select(IQueryable<ContextBooking> bookings,
        Guid actor, bool canManageAny) =>
        bookings.Select(x => new CompanyBookingDto(x.Id, x.CompanyId!.Value, x.ProfessionalId,
            x.SpaceId!.Value, x.Professional.Nome, x.Space!.Nome, x.CustomerId, x.Customer.Name,
            x.ServiceId, x.ServiceName,
            x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime, x.Status.ToString(),
            x.LateCancellation, x.AllowCustomerOverlap, canManageAny || x.ProfessionalId == actor,
            x.SeriesId, x.SeriesIndex, x.CancelledByCustomer, x.CancellationNote,
            x.Company!.ProprietarioId == actor || db.Set<BookingFinancialSnapshot>().Any(s =>
                s.BookingId == x.Id && s.OriginalProfessionalId == actor) ||
            x.ProfessionalId == actor && !db.Set<BookingFinancialSnapshot>().Any(s => s.BookingId == x.Id) ||
            db.PermissoesVinculo.Any(p => p.Vinculo.EmpresaId == x.CompanyId &&
                p.Vinculo.UsuarioId == actor && p.Vinculo.Estado == EstadoVinculo.Ativo &&
                p.Funcao == FuncoesEmpresa.FinanceiroDashboardLer && p.Permitida)));

    private static BusinessException? DatabaseConflict(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                if (postgres.SqlState == PostgresErrorCodes.ExclusionViolation &&
                    postgres.ConstraintName == "excl_v2_cliente_empresa")
                    return new BusinessException(409, "CLIENTE_OCUPADO", "Este cliente já tem atendimento no horário.");
                if (postgres.SqlState == PostgresErrorCodes.ExclusionViolation)
                    return new BusinessException(409, "HORARIO_INDISPONIVEL", "O profissional ou espaço já está ocupado neste horário.");
                if (postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                    return Concurrent();
            }
        }
        return null;
    }

    private static BusinessException Concurrent() =>
        new(409, "CONCORRENCIA_REPETIR", "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
}
