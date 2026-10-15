using System.Data;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Companies;

public sealed class CompanyOperationalDataExportService(IDbContextFactory<AppDbContext> factory,
    AgendaClock agendaClock, TimeProvider clock, IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json)
{
    public const int CollectionLimit = PersonalDataExportService.CollectionLimit;
    public const int ByteLimit = PersonalDataExportService.ByteLimit;

    public async Task<byte[]> ExportAsync(PersonalExportCredential credential, Guid companyId, CancellationToken ct)
    {
        var document = await ReadAsync(credential, companyId, ct);
        using var output = new BoundedOutput(ByteLimit);
        await JsonSerializer.SerializeAsync(output, document, json.Value.JsonSerializerOptions, ct);
        await using var check = await factory.CreateDbContextAsync(ct);
        await using var current = await check.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await check.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await VerifyAsync(check, credential, companyId, ct);
        await current.CommitAsync(ct);
        ct.ThrowIfCancellationRequested();
        return output.ToArray();
    }

    private async Task VerifyAsync(AppDbContext db, PersonalExportCredential credential, Guid companyId,
        CancellationToken ct)
    {
        await credential.VerifyAsync(db, clock, ct);
        if (!await db.Empresas.AsNoTracking().AnyAsync(x => x.Id == companyId &&
            x.ProprietarioId == credential.Actor, ct)) throw BusinessException.NotFound();
    }

    private async Task<CompanyOperationalDataExport> ReadAsync(PersonalExportCredential credential,
        Guid companyId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await VerifyAsync(db, credential, companyId, ct);
        var exportedAt = clock.GetUtcNow();
        var companyRow = await db.Empresas.AsNoTracking().SingleAsync(x => x.Id == companyId, ct);
        var company = new CompanyExportIdentity(companyRow.Id, companyRow.Nome, companyRow.ProprietarioId);
        var limit = await PlanEntitlementPolicy.CompanySpaceLimitAsync(db, companyRow, exportedAt.UtcDateTime, ct);
        var enabled = await PlanEntitlementPolicy.CompanyOperationEnabledAsync(db, companyRow, exportedAt.UtcDateTime, ct);
        var settings = new CompanyExportSettings(agendaClock.ZoneId, limit,
            companyRow.ModoCatalogo.ToString(), companyRow.AllowCustomerOverlap, companyRow.CancellationNoticeHours,
            companyRow.PilotoAtivo, enabled);
        var membershipsQuery = db.VinculosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId);
        var invitationsQuery = db.CompanyInvitations.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (await membershipsQuery.AnyAsync(x => x.AcceptedInvitationId != null &&
                !db.CompanyInvitations.Any(i => i.Id == x.AcceptedInvitationId && i.CompanyId == companyId &&
                    i.InviteeId == x.UsuarioId && i.Role == x.Papel), ct) ||
            await invitationsQuery.AnyAsync(x => x.ReplacesInvitationId != null &&
                (x.ReplacedInvitation!.CompanyId != companyId || x.ReplacedInvitation.InviteeId != x.InviteeId ||
                 x.ReplacedInvitation.Role != x.Role), ct) ||
            await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId != companyId && x.AcceptedInvitationId != null &&
                db.CompanyInvitations.Any(i => i.Id == x.AcceptedInvitationId && i.CompanyId == companyId), ct) ||
            await db.CompanyInvitations.AnyAsync(x => x.CompanyId != companyId &&
                x.ReplacedInvitation != null && x.ReplacedInvitation.CompanyId == companyId, ct)) throw Inconsistent();
        var memberships = await CollectionAsync(membershipsQuery.OrderBy(x => x.Id)
            .Select(x => new CompanyExportMembership(x.Id, x.UsuarioId, x.Papel.ToString(),
                x.Estado.ToString(), x.AcceptedInvitationId)), ct);
        var invitations = await CollectionAsync(invitationsQuery.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Select(x => new CompanyExportInvitation(x.Id, x.InviteeId, x.Role.ToString(), x.Status.ToString(),
                x.CreatedAtUtc, x.ExpiresAtUtc, x.ResolvedAtUtc, x.ReplacesInvitationId)), ct);
        var personIds = memberships.Select(x => x.UserId).Concat(invitations.Select(x => x.InviteeId))
            .Append(company.CurrentOwnerId).Distinct().ToArray();
        CheckCount(personIds.Length);
        var professionalIds = memberships.Where(x => x.Status != nameof(EstadoVinculo.Pendente))
            .Select(x => x.UserId).Append(company.CurrentOwnerId).Distinct().ToArray();
        var people = await CollectionAsync(db.Users.AsNoTracking().Where(x => personIds.Contains(x.Id))
            .OrderBy(x => x.Id).Select(x => new CompanyExportPerson(x.Id, x.Nome)), ct);
        if (people.Count != personIds.Length) throw Inconsistent();
        var spaces = await CollectionAsync(db.EspacosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId)
            .OrderBy(x => x.Id).Select(x => new CompanyExportSpace(x.Id, x.Nome, x.Ativo)), ct);
        var permissionsQuery = db.PermissoesVinculo.AsNoTracking().Where(x => x.Vinculo.EmpresaId == companyId);
        var periodsQuery = db.ContractedPeriods.AsNoTracking().Where(x => x.Invitation.CompanyId == companyId);
        var exitsQuery = db.MembershipExitRequests.AsNoTracking().Where(x => x.Membership.EmpresaId == companyId);
        if (await permissionsQuery.AnyAsync(x => !personIds.Contains(x.ConcedidaPorId), ct) ||
            await periodsQuery.AnyAsync(x => x.Space.EmpresaId != companyId, ct) ||
            await db.ContractedPeriods.AnyAsync(x => x.Invitation.CompanyId != companyId &&
                x.Space.EmpresaId == companyId, ct) ||
            await exitsQuery.AnyAsync(x => x.DecidedById != null && !personIds.Contains(x.DecidedById.Value), ct))
            throw Inconsistent();
        var permissions = await CollectionAsync(permissionsQuery.OrderBy(x => x.VinculoId).ThenBy(x => x.Funcao)
            .Select(x => new CompanyExportPermission(x.VinculoId, x.Funcao, x.Permitida,
                x.ConcedidaPorId, x.ConcedidaEm)), ct);
        var periods = await CollectionAsync(periodsQuery.OrderBy(x => x.Id)
            .Select(x => new CompanyExportContractedPeriod(x.Id, x.InvitationId, x.SpaceId,
                x.DayOfWeek, x.StartsAt, x.EndsAt)), ct);
        var exits = await CollectionAsync(exitsQuery.OrderBy(x => x.RequestedAtUtc).ThenBy(x => x.Id)
            .Select(x => new CompanyExportMembershipExit(x.Id, x.MembershipId, x.DesiredExitDate,
                x.Status.ToString(), x.RequestedAtUtc, x.DecidedAtUtc, x.DecidedById, x.CompletedAtUtc)), ct);

        var customersQuery = db.ContextCustomers.AsNoTracking().Where(x => x.CompanyId == companyId);
        var servicesQuery = db.ContextServices.AsNoTracking().Where(x => x.CompanyId == companyId);
        var bookingsQuery = db.ContextBookings.AsNoTracking().Where(x => x.CompanyId == companyId);
        var proposalsQuery = db.BookingChangeProposals.AsNoTracking().Where(x => x.CompanyId == companyId);
        var reviewsQuery = db.CustomerDuplicateReviews.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (await customersQuery.AnyAsync(x => x.PersonalOwnerId != null || !personIds.Contains(x.RegisteredById), ct) ||
            await servicesQuery.AnyAsync(x => x.PersonalOwnerId != null || x.ProfessionalOwnerId != null &&
                !professionalIds.Contains(x.ProfessionalOwnerId.Value), ct) ||
            await bookingsQuery.AnyAsync(x => x.PersonalOwnerId != null || !professionalIds.Contains(x.ProfessionalId) ||
                x.SpaceId == null || x.Space!.EmpresaId != companyId ||
                x.Customer.CompanyId != companyId || x.Customer.PersonalOwnerId != null ||
                x.Service.CompanyId != companyId || x.Service.PersonalOwnerId != null, ct) ||
            await proposalsQuery.AnyAsync(x => x.PersonalOwnerId != null ||
                !professionalIds.Contains(x.ProfessionalId) || !professionalIds.Contains(x.OriginalProfessionalId) ||
                x.SpaceId == null || x.Space!.EmpresaId != companyId || x.OriginalSpaceId == null ||
                x.OriginalSpace!.EmpresaId != companyId || x.Customer.CompanyId != companyId ||
                x.Customer.PersonalOwnerId != null || x.Booking.CompanyId != companyId ||
                x.Booking.PersonalOwnerId != null || x.Booking.CustomerId != x.CustomerId, ct) ||
            await reviewsQuery.AnyAsync(x => x.PersonalOwnerId != null ||
                x.FirstCustomer.CompanyId != companyId || x.FirstCustomer.PersonalOwnerId != null ||
                x.SecondCustomer.CompanyId != companyId || x.SecondCustomer.PersonalOwnerId != null ||
                !personIds.Contains(x.InitialDetectedById) || x.DecidedById != null &&
                !personIds.Contains(x.DecidedById.Value), ct)) throw Inconsistent();
        if (await db.BookingChangeProposals.AnyAsync(x => x.CompanyId != companyId &&
                (x.Booking.CompanyId == companyId || x.Customer.CompanyId == companyId ||
                 x.Space != null && x.Space.EmpresaId == companyId ||
                 x.OriginalSpace != null && x.OriginalSpace.EmpresaId == companyId), ct) ||
            await db.ContextBookings.AnyAsync(x => x.CompanyId != companyId &&
                (x.Customer.CompanyId == companyId || x.Service.CompanyId == companyId ||
                 x.Space != null && x.Space.EmpresaId == companyId), ct) ||
            await db.CustomerDuplicateReviews.AnyAsync(x => x.CompanyId != companyId &&
                (x.FirstCustomer.CompanyId == companyId || x.SecondCustomer.CompanyId == companyId), ct))
            throw Inconsistent();
        var customers = await CollectionAsync(customersQuery.OrderBy(x => x.Id)
            .Select(x => new CompanyExportCustomer(x.Id, x.Name, x.Email, x.Mobile, x.Active,
                x.RegisteredById, db.CustomerIdentityMergeMembers.Where(member => member.CustomerId == x.Id &&
                        member.Role == CustomerIdentityMergeRole.Source)
                    .Select(member => member.Review.SurvivorCustomerId).SingleOrDefault() ?? x.Id)), ct);
        var services = await CollectionAsync(servicesQuery.OrderBy(x => x.Id)
            .Select(x => new CompanyExportService(x.Id, x.ProfessionalOwnerId, x.Name,
                x.DurationMinutes, x.Price, x.Active)), ct);
        var bookings = await CollectionAsync(bookingsQuery.OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Select(x => new CompanyExportBooking(x.Id, x.ProfessionalId, x.SpaceId!.Value,
                x.CustomerId, x.ServiceId, x.ServiceName, x.DurationMinutes, x.Price, x.Date,
                x.StartTime, x.EndTime, x.StartsAtUtc, x.EndsAtUtc, x.Status.ToString(), x.CreatedAtUtc,
                x.CancelledAtUtc, x.LateCancellation, x.CancelledByCustomer, x.AllowCustomerOverlap,
                x.SeriesId, x.SeriesIndex)), ct);
        var proposals = await CollectionAsync(proposalsQuery.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Select(x => new CompanyExportProposal(x.Id, x.BookingId, x.CustomerId, x.ProfessionalId,
                x.SpaceId!.Value, x.OriginalProfessionalId, x.OriginalSpaceId!.Value, x.OriginalDate,
                x.OriginalStartTime, x.OriginalEndTime, x.OriginalStartsAtUtc, x.OriginalEndsAtUtc,
                x.Date, x.StartTime, x.EndTime, x.StartsAtUtc, x.EndsAtUtc, x.Status.ToString(),
                x.CreatedAtUtc, x.ExpiresAtUtc, x.DecidedAtUtc)), ct);
        var reviews = await CollectionAsync(reviewsQuery.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Select(x => new CompanyExportCustomerReview(x.Id, x.FirstCustomerId, x.SecondCustomerId,
                x.EmailMatches, x.MobileMatches, x.Status.ToString(), x.CreatedAtUtc,
                x.InitialDetectedById, x.DecidedAtUtc, x.DecidedById, x.SurvivorCustomerId,
                x.NameSourceCustomerId, x.EmailSourceCustomerId, x.MobileSourceCustomerId,
                x.ActiveSourceCustomerId)), ct);
        var series = bookings.Where(x => x.SeriesId != null).GroupBy(x => x.SeriesId!.Value)
            .OrderBy(x => x.Key).Select(x => new CompanyExportSeries(x.Key,
                x.OrderBy(b => b.SeriesIndex).ThenBy(b => b.Id).Select(b => b.Id).ToArray())).ToArray();
        CheckCount(series.Length);
        var seriesIds = series.Select(x => x.Id).ToArray();
        if (bookings.Where(x => x.SeriesId != null).GroupBy(x => x.SeriesId)
                .Any(x => x.Select(b => b.CustomerId).Distinct().Count() != 1) ||
            await db.ContextBookings.AnyAsync(x => x.SeriesId != null && seriesIds.Contains(x.SeriesId.Value) &&
                (x.CompanyId != companyId || x.PersonalOwnerId != null), ct)) throw Inconsistent();

        var jobsQuery = db.NotificationJobs.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (await jobsQuery.AnyAsync(x => x.PersonalOwnerId != null || x.Customer.CompanyId != companyId ||
                x.Customer.PersonalOwnerId != null || x.BookingId != null &&
                (x.Booking!.CompanyId != companyId || x.Booking.PersonalOwnerId != null ||
                 x.Booking.CustomerId != x.CustomerId) ||
                x.SeriesId != null && (!seriesIds.Contains(x.SeriesId.Value) ||
                    db.ContextBookings.Any(b => b.SeriesId == x.SeriesId && b.CustomerId != x.CustomerId)) ||
                x.ProposalId != null && (x.Proposal!.CompanyId != companyId ||
                    x.Proposal.PersonalOwnerId != null || x.Proposal.BookingId != x.BookingId ||
                    x.Proposal.CustomerId != x.CustomerId), ct) ||
            await db.NotificationJobs.AnyAsync(x => x.CompanyId != companyId &&
                (x.Customer.CompanyId == companyId || x.Booking != null && x.Booking.CompanyId == companyId ||
                 x.Proposal != null && x.Proposal.CompanyId == companyId ||
                 x.SeriesId != null && seriesIds.Contains(x.SeriesId.Value)), ct)) throw Inconsistent();
        var communications = await CollectionAsync(jobsQuery.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Select(x => new CompanyExportCommunication(x.Id, x.BookingId, x.SeriesId, x.ProposalId,
                x.CustomerId, x.Kind.ToString(), x.Status.ToString(), x.DueAtUtc, x.NextAttemptAtUtc,
                x.BookingStartsAtUtc, x.AttemptCount, x.ManualRetryCount, x.CreatedAtUtc, x.CapturedAtUtc)), ct);
        var captures = await CollectionAsync(db.LocalInboxEntries.AsNoTracking().Where(x => x.Job.CompanyId == companyId)
            .OrderBy(x => x.CapturedAtUtc).ThenBy(x => x.JobId)
            .Select(x => new CompanyExportCommunicationCapture(x.JobId, x.CapturedAtUtc)), ct);
        await transaction.CommitAsync(ct);
        return new(2, exportedAt, "company-operational-basic",
            ["financial", "personal-account", "company-audit", "professional-historical-audit"],
            company, settings, people, spaces, memberships, permissions, invitations, periods,
            exits, customers, services, bookings, series, proposals, reviews, communications, captures);
    }

    private static async Task<List<T>> CollectionAsync<T>(IQueryable<T> query, CancellationToken ct)
    {
        var items = await query.Take(CollectionLimit + 1).ToListAsync(ct);
        CheckCount(items.Count);
        return items;
    }

    private static void CheckCount(int count)
    {
        if (count > CollectionLimit) throw PersonalDataExportService.TooLarge();
    }

    private static BusinessException Inconsistent() => new(409, "EXPORTACAO_DADOS_INCONSISTENTES",
        "Não foi possível exportar dados consistentes. Solicite a revisão dos registros empresariais.");

    private sealed class BoundedOutput(int maximum) : MemoryStream
    {
        private void Check(int length)
        {
            if (Position + length > maximum) throw PersonalDataExportService.TooLarge();
        }
        public override void Write(byte[] buffer, int offset, int count) { Check(count); base.Write(buffer, offset, count); }
        public override void Write(ReadOnlySpan<byte> buffer) { Check(buffer.Length); base.Write(buffer); }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        { Check(count); return base.WriteAsync(buffer, offset, count, ct); }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
        { Check(buffer.Length); return base.WriteAsync(buffer, ct); }
    }
}
