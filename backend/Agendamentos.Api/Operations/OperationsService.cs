using Agendamentos.Api.AI;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Operations;

public sealed class OperationsService(AppDbContext db, TimeProvider clock, ApiCounters counters, IOptions<AssistantOptions> assistant)
{
    public async Task<object> ReadAsync(CancellationToken ct)
    {
        var states = await db.OperationStates.AsNoTracking().OrderBy(x => x.Tipo).ToListAsync(ct);
        var bytes = await db.Database.SqlQuery<long>($"SELECT pg_database_size(current_database()) AS \"Value\"").SingleAsync(ct);
        return new
        {
            verificadoEm = clock.GetUtcNow().UtcDateTime,
            bancoBytes = bytes,
            desde = counters.Since,
            requisicoes = counters.Requests,
            falhasServidor = counters.Failures,
            iaLocalHabilitada = assistant.Value.Enabled,
            consumoApiIaPago = 0,
            execucao = "Mac do responsável; depende de computador ligado e conectado",
            rotinas = states
        };
    }
    public async Task RecordAsync(OperationReport input, CancellationToken ct)
    {
        if (input.Tipo is not ("backup" or "monitor") || string.IsNullOrWhiteSpace(input.Detalhe) || input.Detalhe.Length > 500 || input.Bytes is < 0 || input.Tabelas is < 0)
            throw BusinessException.Invalid();
        var now = clock.GetUtcNow().UtcDateTime;
        if (input.ReferenciaEm > clock.GetUtcNow().AddMinutes(1) || input.Tipo == "backup" && input.Sucesso && input.ReferenciaEm is null)
            throw BusinessException.Invalid();
        var state = await db.OperationStates.SingleOrDefaultAsync(x => x.Tipo == input.Tipo, ct);
        if (state is null)
        {
            state = new() { Tipo = input.Tipo, Detalhe = input.Detalhe };
            db.OperationStates.Add(state);
        }
        state.Sucesso = input.Sucesso;
        state.UltimaTentativa = now;
        if (input.Sucesso) state.UltimoSucesso = input.Tipo == "backup" ? input.ReferenciaEm!.Value.UtcDateTime : now;
        state.Detalhe = input.Detalhe;
        if (input.Sucesso) { state.Bytes = input.Bytes; state.Tabelas = input.Tabelas; }
        await db.SaveChangesAsync(ct);
    }
    public async Task<object> AuditAsync(CancellationToken ct) => await (
        from item in db.AuditEvents.AsNoTracking()
        join user in db.Users on item.ActorId equals user.Id into actors
        from user in actors.DefaultIfEmpty()
        orderby item.OccurredAt descending, item.Id
        select new
        {
            item.Id,
            autorId = item.ActorId,
            autor = user == null ? "Procedimento do sistema" : user.Nome,
            acao = item.Action,
            recursoId = item.ResourceId,
            ocorridoEm = item.OccurredAt
        }).Take(100).ToListAsync(ct);
}
