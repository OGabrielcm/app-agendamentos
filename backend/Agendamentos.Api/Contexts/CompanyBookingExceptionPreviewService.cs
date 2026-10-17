using System.Data;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed class CompanyBookingExceptionPreviewService(IDbContextFactory<AppDbContext> contexts,
    TimeProvider clock, AgendaClock agendaClock)
{
    private const string ContractVersion = "m2-preview-v0.1";
    private const string PreviewContractVersion = "m2-preview-v0.2";

    public Task<CompanyBookingExceptionOptionsDto> OptionsAsync(PersonalExportCredential credential,
        Guid companyId, DateOnly date, CancellationToken ct)
    {
        if (date < DateOnly.FromDateTime(agendaClock.LocalNow)) throw BusinessException.Invalid();
        return ReadAsync(credential, reader => reader.OptionsAsync(credential.Actor, companyId, date, ct),
            (previous, current) => Equivalent(previous, current), ct);
    }

    public Task<CompanyBookingExceptionPreviewDto> PreviewAsync(PersonalExportCredential credential,
        Guid companyId, CompanyBookingExceptionPreviewInput input, CancellationToken ct)
    {
        if (input.ProfessionalId is not Guid professionalId || professionalId == Guid.Empty ||
            input.SpaceId is not Guid spaceId || spaceId == Guid.Empty ||
            input.ServiceId is not Guid serviceId || serviceId == Guid.Empty ||
            input.Date is null || input.StartTime is null) throw BusinessException.Invalid();
        return ReadAsync(credential, reader => reader.PreviewAsync(credential.Actor, companyId, input, ct),
            (previous, current) => Equivalent(previous with { PreviewedAtUtc = current.PreviewedAtUtc }, current), ct);
    }

    private async Task<T> ReadAsync<T>(PersonalExportCredential credential, Func<Reader, Task<T>> readSnapshot,
        Func<T, T, bool> unchanged, CancellationToken ct)
    {
        T result;
        await using (var read = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await read.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await read.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(read, clock, ct);
            result = await readSnapshot(new(read, contexts, clock, agendaClock));
            await transaction.CommitAsync(ct);
        }
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        T current;
        try { current = await readSnapshot(new(check, contexts, clock, agendaClock)); }
        catch (BusinessException error) when (error.Status is 400 or 409) { throw Changed(); }
        if (!unchanged(result, current)) throw Changed();
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private static bool Equivalent<T>(T previous, T current) =>
        JsonSerializer.Serialize(previous) == JsonSerializer.Serialize(current);

    private static BusinessException Changed() => new(409, "PREVIA_EXCECAO_DESATUALIZADA",
        "Os dados ou permissões mudaram durante a consulta. Prepare uma nova prévia.");

    internal sealed class Reader(AppDbContext db, IDbContextFactory<AppDbContext> contexts,
        TimeProvider clock, AgendaClock agendaClock)
    {
        private readonly CompanyService companies = new(db, clock);
        private readonly MembershipExitPolicy exits = new(db);
        private readonly FinancialTermsService terms = new(db, clock, agendaClock, contexts);

        public async Task<CompanyBookingExceptionOptionsDto> OptionsAsync(Guid actor, Guid companyId,
            DateOnly date, CancellationToken ct)
        {
            if (date < DateOnly.FromDateTime(agendaClock.LocalNow)) throw BusinessException.Invalid();
            var (company, manageAny) = await AuthorityAsync(actor, companyId, ct);
            var enabled = await PlanEntitlementPolicy.CompanyOperationEnabledAsync(db, company,
                clock.GetUtcNow().UtcDateTime, ct);
            if (!enabled) return new(ContractVersion, companyId, false, false, agendaClock.ZoneId, [], [], []);
            var blocked = await exits.BlockedProfessionalsAsync(companyId, date, ct);
            var memberships = await db.VinculosEmpresa.AsNoTracking().Include(x => x.Usuario)
                .Where(x => x.EmpresaId == companyId && x.Papel == PapelVinculo.Profissional &&
                    x.Estado == EstadoVinculo.Ativo && x.Usuario.AccessEnabled && !x.Usuario.PendingInvitation &&
                    x.AcceptedInvitationId != null && (manageAny || x.UsuarioId == actor) &&
                    !blocked.Contains(x.UsuarioId))
                .OrderBy(x => x.Usuario.Nome).ThenBy(x => x.UsuarioId).ToListAsync(ct);
            var professionals = new List<CompanyBookingExceptionProfessionalDto>();
            foreach (var membership in memberships)
            {
                var resolved = await terms.ResolveForBookingAsync(membership, date, ct);
                if (resolved.AgreementInvitationId is not Guid root) throw AgreementUnavailable();
                var currentInvitationId = await CurrentAgreementAsync(membership, ct);
                professionals.Add(new(membership.UsuarioId, membership.Usuario.Nome, membership.Id,
                    currentInvitationId, root));
            }
            var spaces = await db.EspacosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId && x.Ativo)
                .OrderBy(x => x.Nome).ThenBy(x => x.Id)
                .Select(x => new CompanyBookingExceptionSpaceDto(x.Id, x.Nome)).ToListAsync(ct);
            var professionalIds = professionals.Select(x => x.Id).ToArray();
            var services = await db.ContextServices.AsNoTracking().Where(x => x.CompanyId == companyId &&
                    x.PersonalOwnerId == null && x.Active &&
                    (company.ModoCatalogo == ModoCatalogo.Centralizado && x.ProfessionalOwnerId == null ||
                     company.ModoCatalogo == ModoCatalogo.PorProfissional && x.ProfessionalOwnerId != null &&
                     professionalIds.Contains(x.ProfessionalOwnerId.Value)))
                .OrderBy(x => x.Name).ThenBy(x => x.Id)
                .Select(x => new CompanyBookingExceptionServiceDto(x.Id, x.Name, x.ProfessionalOwnerId,
                    x.DurationMinutes, x.Price)).ToListAsync(ct);
            return new(ContractVersion, companyId, professionals.Count > 0 && spaces.Count > 0 && services.Count > 0,
                true, agendaClock.ZoneId, professionals, spaces, services);
        }

        public async Task<CompanyBookingExceptionPreviewDto> PreviewAsync(Guid actor, Guid companyId,
            CompanyBookingExceptionPreviewInput input, CancellationToken ct, CompanyBookingExceptionProposal? consented = null)
        {
            var professionalId = input.ProfessionalId!.Value;
            var spaceId = input.SpaceId!.Value;
            var serviceId = input.ServiceId!.Value;
            var date = input.Date!.Value;
            var start = input.StartTime!.Value;
            var (company, manageAny) = await AuthorityAsync(actor, companyId, ct);
            if (!manageAny && professionalId != actor) throw BusinessException.NotFound();
            var membership = await db.VinculosEmpresa.AsNoTracking().Include(x => x.Usuario)
                .SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.UsuarioId == professionalId, ct)
                ?? throw BusinessException.NotFound();
            if (membership.Papel != PapelVinculo.Profissional || membership.Estado != EstadoVinculo.Ativo ||
                !membership.Usuario.AccessEnabled || membership.Usuario.PendingInvitation)
                throw new BusinessException(409, "PROFISSIONAL_INDISPONIVEL",
                    "O profissional não possui vínculo ativo disponível.");
            var space = await db.EspacosEmpresa.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == spaceId && x.EmpresaId == companyId, ct)
                ?? throw BusinessException.NotFound();
            var service = await db.ContextServices.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == serviceId && x.CompanyId == companyId && x.PersonalOwnerId == null, ct)
                ?? throw BusinessException.NotFound();
            if (company.ModoCatalogo == ModoCatalogo.Centralizado && service.ProfessionalOwnerId != null ||
                company.ModoCatalogo == ModoCatalogo.PorProfissional && service.ProfessionalOwnerId != professionalId)
                throw BusinessException.NotFound();
            var slot = consented is null ? BookingSlotValidator.Validate(date, start, service.DurationMinutes, agendaClock)
                : (End: consented.EndTime, StartsAtUtc: consented.StartsAtUtc, EndsAtUtc: consented.EndsAtUtc);
            await exits.EnsureCanBookAsync(companyId, professionalId, date, ct);
            var resolved = await terms.ResolveForBookingAsync(membership, date, ct);
            if (resolved.AgreementInvitationId is not Guid root) throw AgreementUnavailable();
            var currentInvitationId = await CurrentAgreementAsync(membership, ct);
            var agreementPeriods = await db.ContractedPeriods.AsNoTracking()
                .Where(x => x.InvitationId == currentInvitationId)
                .OrderBy(x => x.DayOfWeek).ThenBy(x => x.StartsAt).ThenBy(x => x.SpaceId)
                .Select(x => new
                {
                    x.SpaceId,
                    SpaceName = x.Space.Nome,
                    x.Space.EmpresaId,
                    x.DayOfWeek,
                    x.StartsAt,
                    x.EndsAt
                }).ToListAsync(ct);
            if (agreementPeriods.Count == 0 || agreementPeriods.Any(x => x.EmpresaId != companyId ||
                x.DayOfWeek is < 0 or > 6 || x.StartsAt >= x.EndsAt ||
                x.StartsAt.Ticks % TimeSpan.TicksPerMinute != 0 || x.EndsAt.Ticks % TimeSpan.TicksPerMinute != 0))
                throw AgreementUnavailable();
            var periods = agreementPeriods.Select(x => new CompanyBookingExceptionAgreementPeriodDto(
                x.SpaceId, x.SpaceName, x.DayOfWeek, x.StartsAt, x.EndsAt)).ToArray();
            var withinAgreement = periods.Any(x => x.SpaceId == spaceId &&
                x.DayOfWeek == (int)date.DayOfWeek && x.StartsAt <= start && x.EndsAt >= slot.End);
            var conflicts = new List<CompanyBookingExceptionConflictDto>();
            if (!space.Ativo) conflicts.Add(new("ESPACO_INDISPONIVEL", "O espaço selecionado está inativo."));
            if (!service.Active) conflicts.Add(new("SERVICO_INDISPONIVEL", "O serviço selecionado está inativo."));
            if (!await PlanEntitlementPolicy.CompanyOperationEnabledAsync(db, company, clock.GetUtcNow().UtcDateTime, ct))
                conflicts.Add(new("ASSINATURA_INATIVA", "A empresa não possui direitos vigentes para preparar novos atendimentos."));
            if (withinAgreement)
                conflicts.Add(new("DENTRO_DO_ACORDO", "O intervalo já pertence ao acordo. Use a marcação comum."));
            await AddConflictsAsync(companyId, professionalId, spaceId, currentInvitationId,
                date, start, slot.End, slot.StartsAtUtc, slot.EndsAtUtc, conflicts, ct);
            var preview = new CompanyBookingExceptionPreviewDto(PreviewContractVersion, companyId, professionalId, membership.Usuario.Nome, spaceId, space.Nome,
                serviceId, service.Name, service.DurationMinutes, service.Price, date, start, slot.End,
                agendaClock.ZoneId, clock.GetUtcNow().UtcDateTime,
                new(membership.Id, currentInvitationId, root, periods), withinAgreement,
                !withinAgreement && conflicts.Count == 0, resolved.Version?.Currency is not null ? "Known" : "Unknown",
                conflicts, new(new(true, false), new(true, false)), false, string.Empty);
            return preview with { PreviewDigest = CompanyBookingExceptionDigests.Preview(preview, slot.StartsAtUtc, slot.EndsAtUtc) };
        }

        private async Task<Guid> CurrentAgreementAsync(VinculoEmpresa membership, CancellationToken ct)
        {
            if (membership.AcceptedInvitationId is not Guid invitationId ||
                !await db.VinculosEmpresa.AsNoTracking().AnyAsync(x => x.Id == membership.Id &&
                    x.EmpresaId == membership.EmpresaId && x.UsuarioId == membership.UsuarioId &&
                    x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo &&
                    x.Usuario.AccessEnabled && !x.Usuario.PendingInvitation && x.AcceptedInvitationId == invitationId &&
                    db.CompanyInvitations.Any(invitation => invitation.Id == invitationId &&
                        invitation.CompanyId == x.EmpresaId && invitation.InviteeId == x.UsuarioId &&
                        invitation.Role == PapelVinculo.Profissional && invitation.Status == InvitationStatus.Accepted), ct))
                throw AgreementUnavailable();
            return invitationId;
        }

        private async Task<(Empresa Company, bool ManageAny)> AuthorityAsync(Guid actor, Guid companyId,
            CancellationToken ct)
        {
            var company = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == companyId, ct)
                ?? throw BusinessException.NotFound();
            var manageAny = await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct);
            if (!manageAny && !await db.VinculosEmpresa.AsNoTracking().AnyAsync(x =>
                x.EmpresaId == companyId && x.UsuarioId == actor && x.Papel == PapelVinculo.Profissional &&
                x.Estado == EstadoVinculo.Ativo && x.AcceptedInvitationId != null, ct))
                throw BusinessException.NotFound();
            return (company, manageAny);
        }

        private async Task AddConflictsAsync(Guid companyId, Guid professionalId, Guid spaceId,
            Guid currentInvitationId, DateOnly date, TimeOnly start, TimeOnly end, DateTime startsAtUtc,
            DateTime endsAtUtc, List<CompanyBookingExceptionConflictDto> conflicts, CancellationToken ct)
        {
            var booked = db.ContextBookings.AsNoTracking().Where(x => x.Status != ContextBookingStatus.Cancelado &&
                x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc);
            if (await booked.AnyAsync(x => x.ProfessionalId == professionalId, ct))
                conflicts.Add(new("PROFISSIONAL_OCUPADO", "O profissional possui impedimento neste intervalo."));
            if (await booked.AnyAsync(x => x.CompanyId == companyId && x.SpaceId == spaceId, ct))
                conflicts.Add(new("ESPACO_OCUPADO", "O espaço possui impedimento neste intervalo."));
            var now = clock.GetUtcNow().UtcDateTime;
            if (await db.BookingChangeProposals.AsNoTracking().AnyAsync(x =>
                x.Status == BookingProposalStatus.Pending && x.ExpiresAtUtc > now &&
                x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc &&
                (x.ProfessionalId == professionalId || x.CompanyId == companyId && x.SpaceId == spaceId), ct))
                conflicts.Add(new("HORARIO_EM_PROPOSTA", "O profissional ou espaço possui proposta pendente neste intervalo."));
            var periods = db.ContractedPeriods.AsNoTracking().Where(x => x.InvitationId != currentInvitationId &&
                x.DayOfWeek == (int)date.DayOfWeek && x.StartsAt < end && x.EndsAt > start &&
                (x.Invitation.Status == InvitationStatus.Accepted && db.VinculosEmpresa.Any(v =>
                    v.AcceptedInvitationId == x.InvitationId && v.Estado == EstadoVinculo.Ativo) ||
                 x.Invitation.Status == InvitationStatus.Pending && x.Invitation.ExpiresAtUtc > now));
            if (await periods.AnyAsync(x => x.Invitation.Status == InvitationStatus.Accepted &&
                x.Invitation.InviteeId == professionalId && x.Invitation.CompanyId != companyId, ct))
                conflicts.Add(new("PROFISSIONAL_CONTRATADO", "O profissional possui período contratado que impede este intervalo."));
            if (await periods.AnyAsync(x => x.SpaceId == spaceId && x.Invitation.CompanyId == companyId, ct))
                conflicts.Add(new("ESPACO_RESERVADO", "O espaço possui período reservado que impede este intervalo."));
        }

        private static BusinessException AgreementUnavailable() => new(409, "ACORDO_INDISPONIVEL",
            "O profissional precisa de acordo aceito vigente para preparar uma exceção.");
    }
}
