using Agendamentos.Api.Data;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Companies;

public sealed class MembershipExitPolicy(AppDbContext db)
{
    public static IQueryable<ContextBooking> UnresolvedBookings(AppDbContext db,
        Guid companyId, Guid professionalId, DateOnly exitDate) =>
        db.ContextBookings.Where(x => x.CompanyId == companyId &&
            x.ProfessionalId == professionalId && x.Status == ContextBookingStatus.Agendado &&
            x.Date >= exitDate);

    public async Task EnsureCanBookAsync(Guid companyId, Guid professionalId, DateOnly date,
        CancellationToken ct)
    {
        var exitDate = await ApprovedExitDateAsync(companyId, professionalId, ct);
        if (exitDate is not null && date >= exitDate)
            throw new BusinessException(409, "SAIDA_APROVADA",
                "A saída desse profissional já foi aprovada para a data escolhida.");
    }

    public Task<DateOnly?> ApprovedExitDateAsync(Guid companyId, Guid professionalId,
        CancellationToken ct) => db.MembershipExitRequests.AsNoTracking()
        .Where(x => x.Membership.EmpresaId == companyId &&
            x.Membership.UsuarioId == professionalId &&
            x.Membership.Estado == EstadoVinculo.Ativo &&
            x.Status == MembershipExitStatus.Approved)
        .Select(x => (DateOnly?)x.DesiredExitDate).SingleOrDefaultAsync(ct);

    public Task<Guid[]> BlockedProfessionalsAsync(Guid companyId, DateOnly date,
        CancellationToken ct) => db.MembershipExitRequests.AsNoTracking()
        .Where(x => x.Membership.EmpresaId == companyId &&
            x.Membership.Estado == EstadoVinculo.Ativo &&
            x.Status == MembershipExitStatus.Approved && x.DesiredExitDate <= date)
        .Select(x => x.Membership.UsuarioId).Distinct().ToArrayAsync(ct);
}
