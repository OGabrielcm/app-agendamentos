using Agendamentos.Api.Services;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.AI;

// Limite de recursos da instância local; uma chamada por vez evita disputar a memória do modelo.
public sealed class AssistantQuota(TimeProvider clock, IOptions<AssistantOptions> options)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateOnly _day;
    private int _attempts;

    public async Task<IDisposable> EnterAsync(CancellationToken ct)
    {
        if (!await _gate.WaitAsync(0, ct)) throw Limited();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (_day != today) { _day = today; _attempts = 0; }
        if (_attempts >= options.Value.DailyRequestLimit) { _gate.Release(); throw Limited(); }
        _attempts++;
        return new Lease(_gate);
    }

    private static BusinessException Limited() => new(429, "IA_LIMITE", "O assistente está ocupado ou atingiu o limite local. Use o formulário ou tente mais tarde.");
    private sealed class Lease(SemaphoreSlim gate) : IDisposable
    {
        private int _disposed;
        public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) gate.Release(); }
    }
}
