using System.Data;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Companies;

public sealed record CompanyClosureBooking(Guid Id, string CustomerName, string ServiceName,
    int DurationMinutes, decimal Price, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime,
    Guid ProfessionalId, string ProfessionalName, Guid SpaceId, string SpaceName,
    Guid? SeriesId, int? SeriesIndex, bool HasStarted);
public sealed record CompanyClosureProposal(Guid Id, Guid BookingId, string CustomerName,
    DateOnly OriginalDate, TimeOnly OriginalStartTime, DateOnly ProposedDate,
    TimeOnly ProposedStartTime, TimeOnly ProposedEndTime, Guid ProfessionalId,
    string ProfessionalName, Guid SpaceId, string SpaceName, DateTime ExpiresAtUtc);
public sealed record CompanyClosurePreview(Guid CompanyId, string CompanyName, DateOnly Date,
    string TimeZoneId, DateTime QueriedAtUtc, IReadOnlyList<CompanyClosureBooking> Bookings,
    IReadOnlyList<CompanyClosureProposal> BookingProposals,
    IReadOnlyList<CompanyClosureProposal> IncomingProposals);

// Inventário somente de leitura. Não confirma fechamento nem decide o destino de reservas iniciadas.
public sealed class CompanyClosurePreviewService(AppDbContext db, AgendaClock agendaClock, TimeProvider clock)
{
    public async Task<CompanyClosurePreview> GetAsync(Guid actor, Guid companyId, DateOnly date, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var company = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == companyId && x.ProprietarioId == actor, ct) ?? throw BusinessException.NotFound();
        var now = clock.GetUtcNow().UtcDateTime;
        var rows = await db.ContextBookings.AsNoTracking().Where(x => x.CompanyId == companyId &&
                x.Date == date && x.Status == ContextBookingStatus.Agendado)
            .Include(x => x.Customer).Include(x => x.Service).Include(x => x.Professional).Include(x => x.Space)
            .OrderBy(x => x.StartsAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        foreach (var row in rows)
            if (row.PersonalOwnerId != null || row.Customer.CompanyId != companyId ||
                row.Service.CompanyId != companyId || row.Space?.EmpresaId != companyId)
                throw Inconsistent();

        var ids = rows.Select(x => x.Id).ToArray();
        var proposals = await db.BookingChangeProposals.AsNoTracking().Where(x =>
                x.Status == BookingProposalStatus.Pending &&
                x.ExpiresAtUtc > now && x.Booking.Status == ContextBookingStatus.Agendado &&
                (ids.Contains(x.BookingId) || x.Date == date &&
                    (x.CompanyId == companyId || x.Booking.CompanyId == companyId)))
            .Include(x => x.Booking).ThenInclude(x => x.Space)
            .Include(x => x.Customer).Include(x => x.Professional).Include(x => x.Space)
            .OrderBy(x => x.StartsAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        foreach (var proposal in proposals)
            if (proposal.CompanyId != companyId || proposal.PersonalOwnerId != null || proposal.Booking.CompanyId != companyId ||
                proposal.Booking.PersonalOwnerId != null || proposal.Booking.CustomerId != proposal.CustomerId ||
                proposal.Customer.CompanyId != companyId || proposal.Space?.EmpresaId != companyId ||
                proposal.Booking.Space?.EmpresaId != companyId)
                throw Inconsistent();

        var professionalIds = rows.Select(x => x.ProfessionalId)
            .Concat(proposals.Select(x => x.ProfessionalId)).Distinct().ToArray();
        // Vínculos encerrados continuam identificando profissionais do histórico desta empresa.
        var contextProfessionals = (await db.VinculosEmpresa.AsNoTracking().Where(x =>
                x.EmpresaId == companyId && professionalIds.Contains(x.UsuarioId) &&
                x.Estado != EstadoVinculo.Pendente).Select(x => x.UsuarioId).ToListAsync(ct)).ToHashSet();
        contextProfessionals.Add(company.ProprietarioId);
        if (professionalIds.Any(x => !contextProfessionals.Contains(x))) throw Inconsistent();

        var bookings = rows.Select(x => new CompanyClosureBooking(x.Id, x.Customer.Name, x.ServiceName,
            x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime, x.ProfessionalId,
            x.Professional.Nome, x.SpaceId!.Value, x.Space!.Nome, x.SeriesId, x.SeriesIndex,
            x.StartsAtUtc <= now)).ToArray();
        CompanyClosureProposal Map(BookingChangeProposal x) => new(x.Id, x.BookingId, x.Customer.Name,
            x.Booking.Date, x.Booking.StartTime, x.Date, x.StartTime, x.EndTime, x.ProfessionalId,
            x.Professional.Nome, x.SpaceId!.Value, x.Space!.Nome, x.ExpiresAtUtc);
        var outgoing = proposals.Where(x => ids.Contains(x.BookingId)).Select(Map).ToArray();
        var incoming = proposals.Where(x => !ids.Contains(x.BookingId)).Select(Map).ToArray();
        await transaction.CommitAsync(ct);
        return new(company.Id, company.Nome, date, agendaClock.ZoneId, now, bookings, outgoing, incoming);
    }

    private static BusinessException Inconsistent() => new(409, "PREVIA_INCONSISTENTE",
        "Os dados da data não permitem uma prévia consistente. Confira os registros antes de continuar.");
}
