using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;

namespace Agendamentos.Api.Interfaces;

public interface IRepository
{
    Task<T?> FindAsync<T>(Guid id, CancellationToken ct) where T : class;
    Task<List<T>> ListAsync<T>(bool? ativo, CancellationToken ct) where T : class, ICadastro;
    void Add<T>(T entity) where T : class;
    void Remove<T>(T entity) where T : class;
    Task FlushAsync(CancellationToken ct);
    Task<List<SlotDto>> BusyAsync(DateOnly date, Guid? provider, Guid? ignore, CancellationToken ct);
    Task<bool> HasBookingsAsync(CadastroTipo type, Guid id, DateTime? after, CancellationToken ct);
    Task<bool> HasProviderAccountAsync(Guid id, CancellationToken ct);
    Task<List<ServicoDisponibilidade>> WindowsAsync(Guid serviceId, CancellationToken ct);
    Task<List<Agendamento>> FutureBookingsAsync(Guid serviceId, DiaSemana day, DateTime after, CancellationToken ct);
    Task<List<AgendamentoDto>> AgendaPeriodAsync(DateOnly start, DateOnly end, Guid? providerId, CancellationToken ct);
    Task<(int Total, List<AgendamentoDto> Records)> CustomerHistoryAsync(Guid customer, DateTime now, bool upcoming, int page, CancellationToken ct);
    Task<List<AgendamentoDto>> AgendaAsync(DateOnly? date, Guid? providerId, IReadOnlyList<Guid>? ids, CancellationToken ct);
}
public interface IUnitOfWork
{
    Task<T> ReadAsync<T>(Func<IRepository, CancellationToken, Task<T>> action, CancellationToken ct);
    Task<T> WriteAsync<T>(Func<IRepository, CancellationToken, Task<T>> action, CancellationToken ct);
}
