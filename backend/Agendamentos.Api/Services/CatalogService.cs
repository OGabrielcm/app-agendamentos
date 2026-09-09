using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;

namespace Agendamentos.Api.Services;

public sealed class CatalogService(IUnitOfWork unit, AgendaClock clock) : ICatalogService
{
    public Task<IReadOnlyList<PrestadorDto>> PrestadoresAsync(bool? ativo, CancellationToken ct) =>
        unit.ReadAsync<IReadOnlyList<PrestadorDto>>(async (r, c) => (await r.ListAsync<Prestador>(ativo, c)).Select(Dto.From).ToList(), ct);
    public Task<IReadOnlyList<ClienteDto>> ClientesAsync(bool? ativo, CancellationToken ct) =>
        unit.ReadAsync<IReadOnlyList<ClienteDto>>(async (r, c) => (await r.ListAsync<Cliente>(ativo, c)).Select(Dto.From).ToList(), ct);
    public Task<IReadOnlyList<ServicoDto>> ServicosAsync(bool? ativo, CancellationToken ct) =>
        unit.ReadAsync<IReadOnlyList<ServicoDto>>(async (r, c) => (await r.ListAsync<Servico>(ativo, c)).Select(Dto.From).ToList(), ct);
    public Task<PrestadorDto> PrestadorAsync(Guid id, CancellationToken ct) => unit.ReadAsync(async (r, c) => Dto.From(await Required<Prestador>(r, id, c)), ct);
    public Task<ClienteHistoricoDto> CustomerHistoryAsync(Guid id, bool upcoming, int page, CancellationToken ct)
    {
        if (page is < 1 or > 10000) throw BusinessException.Invalid();
        return unit.ReadAsync(async (r, c) =>
        {
            var customer = await Required<Cliente>(r, id, c);
            var history = await r.CustomerHistoryAsync(id, clock.LocalNow, upcoming, page, c);
            return new ClienteHistoricoDto(id, customer.Nome, upcoming, page, history.Total, clock.ZoneId, history.Records);
        }, ct);
    }
    public Task<ClienteDto> ClienteAsync(Guid id, CancellationToken ct) => unit.ReadAsync(async (r, c) => Dto.From(await Required<Cliente>(r, id, c)), ct);
    public Task<ServicoDto> ServicoAsync(Guid id, CancellationToken ct) => unit.ReadAsync(async (r, c) => Dto.From(await Required<Servico>(r, id, c)), ct);

    public Task<PrestadorDto> SaveAsync(Guid? id, PrestadorInput input, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        var name = Text(input.Nome, 150);
        var active = Active(id, input.Ativo);
        var entity = id.HasValue ? await Required<Prestador>(r, id.Value, c) : new Prestador { Nome = name };
        await CheckInactive(r, CadastroTipo.Prestador, entity.Id, active, c);
        entity.Nome = name; entity.Ativo = active;
        if (!id.HasValue) r.Add(entity);
        return Dto.From(entity);
    }, ct);
    public Task<ClienteDto> SaveAsync(Guid? id, ClienteInput input, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        var name = Text(input.Nome, 150);
        var phone = Text(input.Telefone, 30);
        var active = Active(id, input.Ativo);
        var entity = id.HasValue ? await Required<Cliente>(r, id.Value, c) : new Cliente { Nome = name, Telefone = phone };
        await CheckInactive(r, CadastroTipo.Cliente, entity.Id, active, c);
        entity.Nome = name; entity.Telefone = phone; entity.Ativo = active;
        if (!id.HasValue) r.Add(entity);
        return Dto.From(entity);
    }, ct);
    public Task<ServicoDto> SaveAsync(Guid? id, ServicoInput input, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        var name = Text(input.Nome, 150);
        var active = Active(id, input.Ativo);
        if (input.DuracaoMinutos is null or < 1 or > 1439 || input.RequerPrestador is null ||
            input.Preco is < 0 or > 9999999999.99m || input.Preco.HasValue && decimal.Round(input.Preco.Value, 2) != input.Preco.Value)
            throw BusinessException.Invalid();
        var entity = id.HasValue ? await Required<Servico>(r, id.Value, c) : new Servico { Nome = name };
        var now = clock.LocalNow;
        if ((!active || id.HasValue && (entity.DuracaoMinutos != input.DuracaoMinutos || entity.RequerPrestador != input.RequerPrestador)) &&
            await r.HasBookingsAsync(CadastroTipo.Servico, entity.Id, now, c)) throw BusinessException.FutureBookings();
        entity.Nome = name; entity.Ativo = active; entity.Preco = input.Preco;
        entity.DuracaoMinutos = input.DuracaoMinutos.Value; entity.RequerPrestador = input.RequerPrestador.Value;
        if (!id.HasValue) r.Add(entity);
        return Dto.From(entity);
    }, ct);
    public Task DeleteAsync(CadastroTipo type, Guid id, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        object entity = type switch
        {
            CadastroTipo.Cliente => await Required<Cliente>(r, id, c),
            CadastroTipo.Prestador => await Required<Prestador>(r, id, c),
            CadastroTipo.Servico => await Required<Servico>(r, id, c),
            _ => throw BusinessException.Invalid()
        };
        if (await r.HasBookingsAsync(type, id, null, c) || type == CadastroTipo.Prestador && await r.HasProviderAccountAsync(id, c))
            throw BusinessException.Linked();
        switch (entity)
        {
            case Cliente cliente: r.Remove(cliente); break;
            case Prestador prestador: r.Remove(prestador); break;
            case Servico servico:
                foreach (var window in await r.WindowsAsync(id, c)) r.Remove(window);
                r.Remove(servico); break;
        }
        return true;
    }, ct);
    public Task<IReadOnlyList<DisponibilidadeDto>> WindowsAsync(Guid id, CancellationToken ct) => unit.ReadAsync<IReadOnlyList<DisponibilidadeDto>>(async (r, c) =>
    {
        await Required<Servico>(r, id, c);
        return (await r.WindowsAsync(id, c)).Select(Dto.From).ToList();
    }, ct);
    public Task<DisponibilidadeResult> SaveWindowAsync(Guid id, DiaSemana day, DisponibilidadeInput input, CancellationToken ct) => unit.WriteAsync(async (r, c) =>
    {
        if (!Enum.IsDefined(day) || input.Ativo is null || input.HorarioAbertura is null || input.HorarioFechamento is null ||
            input.HorarioAbertura >= input.HorarioFechamento || input.HorarioAbertura.Value.Ticks % TimeSpan.TicksPerMinute != 0 ||
            input.HorarioFechamento.Value.Ticks % TimeSpan.TicksPerMinute != 0) throw BusinessException.Invalid();
        await Required<Servico>(r, id, c);
        var window = (await r.WindowsAsync(id, c)).SingleOrDefault(x => x.DiaSemana == day);
        if (window is null) { window = new() { ServicoId = id, DiaSemana = day }; r.Add(window); }
        window.HorarioAbertura = input.HorarioAbertura.Value; window.HorarioFechamento = input.HorarioFechamento.Value; window.Ativo = input.Ativo.Value;
        var affected = (await r.FutureBookingsAsync(id, day, clock.LocalNow, c))
            .Where(x => !window.Ativo || x.HoraInicio < window.HorarioAbertura || x.HoraFim > window.HorarioFechamento).ToList();
        foreach (var booking in affected) booking.Status = StatusAgendamento.Cancelado;
        var cancelled = affected.Count == 0 ? [] : await r.AgendaAsync(null, null, affected.Select(x => x.Id).ToList(), c);
        // A projeção SQL ainda vê o estado anterior ao SaveChanges da unidade de trabalho.
        return new DisponibilidadeResult(Dto.From(window), cancelled.Select(x => x with { Status = StatusAgendamento.Cancelado }).ToList());
    }, ct);
    private async Task CheckInactive(IRepository r, CadastroTipo type, Guid id, bool active, CancellationToken ct)
    {
        if (!active && await r.HasBookingsAsync(type, id, clock.LocalNow, ct)) throw BusinessException.FutureBookings();
    }
    private static async Task<T> Required<T>(IRepository r, Guid id, CancellationToken ct) where T : class => await r.FindAsync<T>(id, ct) ?? throw BusinessException.NotFound();
    private static bool Active(Guid? id, bool? value) => id.HasValue && !value.HasValue ? throw BusinessException.Invalid() : value ?? true;
    public static string Text(string? value, int max)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > max ? throw BusinessException.Invalid() : text;
    }
}
