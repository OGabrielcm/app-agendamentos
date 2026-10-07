using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed record MyContextBookingDto(Guid Id, Guid? CompanyId, string? CompanyName,
    string CustomerName, string ServiceName, DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, string Status, bool CancelledByCustomer, string? CancellationNote,
    Guid? SeriesId = null, int? SeriesIndex = null, bool CanReadFinancialSnapshot = false);
public sealed record MyContractedBlockDto(Guid CompanyId, string CompanyName, string SpaceName,
    DateOnly Date, TimeOnly StartTime, TimeOnly EndTime);
public sealed record MyContextCalendarDto(IReadOnlyList<MyContextBookingDto> Bookings,
    IReadOnlyList<MyContractedBlockDto> ContractedBlocks);

public sealed class MyContextCalendarService(AppDbContext db)
{
    public async Task<MyContextCalendarDto> GetAsync(Guid actor, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 31)
            throw BusinessException.Invalid();

        var memberships = await db.VinculosEmpresa.AsNoTracking()
            .Where(x => x.UsuarioId == actor && x.Papel == PapelVinculo.Profissional &&
                x.Estado == EstadoVinculo.Ativo && x.AcceptedInvitationId != null)
            .Select(x => new { x.EmpresaId, x.AcceptedInvitationId })
            .ToListAsync(ct);
        var owned = await db.Empresas.AsNoTracking().Where(x => x.ProprietarioId == actor)
            .Select(x => x.Id).ToListAsync(ct);
        var companies = memberships.Select(x => x.EmpresaId).Concat(owned).Distinct().ToArray();
        var bookings = await db.ContextBookings.AsNoTracking()
            .Where(x => x.Date >= from && x.Date <= to && x.ProfessionalId == actor &&
                (x.PersonalOwnerId == actor || x.CompanyId != null && companies.Contains(x.CompanyId.Value)))
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Select(x => new MyContextBookingDto(x.Id, x.CompanyId,
                x.CompanyId == null ? null : x.Company!.Nome, x.Customer.Name,
                x.ServiceName, x.Date, x.StartTime, x.EndTime, x.Status.ToString(),
                x.CancelledByCustomer, x.CancellationNote, x.SeriesId, x.SeriesIndex,
                x.PersonalOwnerId == actor || x.Company!.ProprietarioId == actor ||
                db.Set<BookingFinancialSnapshot>().Any(s => s.BookingId == x.Id && s.OriginalProfessionalId == actor) ||
                !db.Set<BookingFinancialSnapshot>().Any(s => s.BookingId == x.Id) ||
                db.PermissoesVinculo.Any(p => p.Vinculo.EmpresaId == x.CompanyId &&
                    p.Vinculo.UsuarioId == actor && p.Vinculo.Estado == EstadoVinculo.Ativo &&
                    p.Funcao == FuncoesEmpresa.FinanceiroDashboardLer && p.Permitida)))
            .ToListAsync(ct);

        var invitationIds = memberships.Where(x => x.AcceptedInvitationId != null)
            .Select(x => x.AcceptedInvitationId!.Value).ToArray();
        var periods = await db.ContractedPeriods.AsNoTracking()
            .Where(x => invitationIds.Contains(x.InvitationId) &&
                x.Invitation.Status == InvitationStatus.Accepted)
            .Select(x => new
            {
                x.Invitation.CompanyId,
                CompanyName = x.Invitation.Company.Nome,
                SpaceName = x.Space.Nome,
                x.DayOfWeek,
                x.StartsAt,
                x.EndsAt
            })
            .ToListAsync(ct);
        var blocks = new List<MyContractedBlockDto>();
        for (var day = from; ; day = day.AddDays(1))
        {
            foreach (var period in periods)
                if (period.DayOfWeek == (int)day.DayOfWeek)
                    blocks.Add(new(period.CompanyId, period.CompanyName, period.SpaceName,
                        day, period.StartsAt, period.EndsAt));
            if (day == to) break;
        }
        blocks.Sort((left, right) =>
        {
            var date = left.Date.CompareTo(right.Date);
            return date != 0 ? date : left.StartTime.CompareTo(right.StartTime);
        });
        return new(bookings, blocks);
    }
}
