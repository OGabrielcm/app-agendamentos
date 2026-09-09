using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Repositories;

public sealed class CatalogRepository(AppDbContext db) : IRepository
{
    public async Task<T?> FindAsync<T>(Guid id, CancellationToken ct) where T : class => await db.Set<T>().FindAsync([id], ct);
    public Task<List<T>> ListAsync<T>(bool? ativo, CancellationToken ct) where T : class, ICadastro => db.Set<T>()
        .Where(x => !ativo.HasValue || x.Ativo == ativo.Value).OrderBy(x => x.Nome).ThenBy(x => x.Id).ToListAsync(ct);
    public void Add<T>(T entity) where T : class => db.Set<T>().Add(entity);
    public void Remove<T>(T entity) where T : class => db.Set<T>().Remove(entity);
    // Persiste dentro da transação da unidade de trabalho, sem realizar commit.
    public Task FlushAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
    public Task<List<SlotDto>> BusyAsync(DateOnly date, Guid? provider, Guid? ignore, CancellationToken ct) => db.Agendamentos
        .Where(x => x.Data == date && x.PrestadorId == provider && x.Status != StatusAgendamento.Cancelado && (!ignore.HasValue || x.Id != ignore.Value))
        .Select(x => new SlotDto(x.HoraInicio, x.HoraFim)).ToListAsync(ct);
    public Task<bool> HasProviderAccountAsync(Guid id, CancellationToken ct) => db.Users.AnyAsync(x => x.PrestadorId == id, ct);
    public Task<List<ServicoDisponibilidade>> WindowsAsync(Guid serviceId, CancellationToken ct) =>
        db.ServicoDisponibilidades.Where(x => x.ServicoId == serviceId).OrderBy(x => x.DiaSemana).ToListAsync(ct);

    public Task<bool> HasBookingsAsync(CadastroTipo type, Guid id, DateTime? after, CancellationToken ct)
    {
        var query = type switch
        {
            CadastroTipo.Cliente => db.Agendamentos.Where(x => x.ClienteId == id),
            CadastroTipo.Prestador => db.Agendamentos.Where(x => x.PrestadorId == id),
            CadastroTipo.Servico => db.Agendamentos.Where(x => x.ServicoId == id),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return (after.HasValue ? Future(query, after.Value) : query).AnyAsync(ct);
    }
    public Task<List<Agendamento>> FutureBookingsAsync(Guid serviceId, DiaSemana day, DateTime after, CancellationToken ct) =>
        Future(db.Agendamentos.Where(x => x.ServicoId == serviceId && (int)x.Data.DayOfWeek == (int)day), after).ToListAsync(ct);
    private static IQueryable<Agendamento> Future(IQueryable<Agendamento> query, DateTime after)
    {
        var date = DateOnly.FromDateTime(after);
        var time = TimeOnly.FromDateTime(after);
        return query.Where(x => x.Status == StatusAgendamento.Agendado && (x.Data > date || x.Data == date && x.HoraInicio > time));
    }
    public Task<List<AgendamentoDto>> AgendaAsync(DateOnly? date, Guid? providerId, IReadOnlyList<Guid>? ids, CancellationToken ct)
    {
        var query = db.Agendamentos.AsQueryable();
        if (date.HasValue) query = query.Where(x => x.Data == date.Value);
        if (providerId.HasValue) query = query.Where(x => x.PrestadorId == providerId.Value);
        if (ids is not null) query = query.Where(x => ids.Contains(x.Id));
        return Project(query.OrderBy(x => x.HoraInicio).ThenBy(x => x.Id)).ToListAsync(ct);
    }
    public Task<List<AgendamentoDto>> AgendaPeriodAsync(DateOnly start, DateOnly end, Guid? providerId, CancellationToken ct) =>
        Project(db.Agendamentos.Where(x => x.Data >= start && x.Data <= end && (!providerId.HasValue || x.PrestadorId == providerId))
            .OrderBy(x => x.Data).ThenBy(x => x.HoraInicio).ThenBy(x => x.Id)).ToListAsync(ct);

    public async Task<(int Total, List<AgendamentoDto> Records)> CustomerHistoryAsync(Guid customer, DateTime now, bool upcoming, int page, CancellationToken ct)
    {
        var date = DateOnly.FromDateTime(now); var time = TimeOnly.FromDateTime(now);
        var query = db.Agendamentos.Where(x => x.ClienteId == customer &&
            (x.Status == StatusAgendamento.Agendado && (x.Data > date || x.Data == date && x.HoraFim > time)) == upcoming);
        var total = await query.CountAsync(ct);
        query = upcoming ? query.OrderBy(x => x.Data).ThenBy(x => x.HoraInicio).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.Data).ThenByDescending(x => x.HoraInicio).ThenBy(x => x.Id);
        return (total, await Project(query.Skip((page - 1) * 25).Take(25)).ToListAsync(ct));
    }

    private IQueryable<AgendamentoDto> Project(IQueryable<Agendamento> query) =>
        from a in query
        join c in db.Clientes on a.ClienteId equals c.Id
        join s in db.Servicos on a.ServicoId equals s.Id
        join p in db.Prestadores on a.PrestadorId equals p.Id into providers
        from p in providers.DefaultIfEmpty()
        select new AgendamentoDto(a.Id, c.Id, c.Nome, c.Telefone, s.Id, s.Nome, a.PrestadorId,
            p == null ? null : p.Nome, a.Data, a.HoraInicio, a.HoraFim, a.Status);
}
