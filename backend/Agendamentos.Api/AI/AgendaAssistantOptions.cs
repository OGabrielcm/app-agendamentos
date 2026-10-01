using Microsoft.Extensions.Options;

namespace Agendamentos.Api.AI;

public sealed class AgendaAssistantOptions
{
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = "http://127.0.0.1:11434/";
    public string Model { get; set; } = "qwen3:4b";
    public int TimeoutSeconds { get; set; } = 90;
    public int DailyRequestLimit { get; set; } = 100;
}

public sealed class AgendaAssistantOptionsValidator : IValidateOptions<AgendaAssistantOptions>
{
    public ValidateOptionsResult Validate(string? name, AgendaAssistantOptions options)
    {
        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != "http" || endpoint.Host != "127.0.0.1" ||
            endpoint.AbsolutePath != "/" || endpoint.UserInfo != "" || endpoint.Query != "" || endpoint.Fragment != "" ||
            options.Model != "qwen3:4b" || options.TimeoutSeconds is < 10 or > 180 ||
            options.DailyRequestLimit is < 1 or > 1000)
            return ValidateOptionsResult.Fail("Configure a IA exclusivamente local com limites válidos.");
        return ValidateOptionsResult.Success;
    }
}

public sealed class AgendaAssistantQuota(TimeProvider time, IOptions<AgendaAssistantOptions> options)
{
    private readonly object _sync = new();
    private readonly Dictionary<Guid, DateTimeOffset> _last = [];
    private DateOnly _day;
    private int _count;
    private bool _busy;

    public IDisposable Enter(Guid actor)
    {
        lock (_sync)
        {
            var now = time.GetUtcNow();
            var day = DateOnly.FromDateTime(now.UtcDateTime);
            if (_day != day) { _day = day; _count = 0; _last.Clear(); }
            if (_busy || _count >= options.Value.DailyRequestLimit ||
                _last.TryGetValue(actor, out var last) && now - last < TimeSpan.FromSeconds(10))
                throw new Services.BusinessException(429, "IA_LIMITE", "Aguarde antes de consultar a IA novamente.");
            _busy = true;
            _count++;
            _last[actor] = now;
            return new Lease(this);
        }
    }

    private sealed class Lease(AgendaAssistantQuota owner) : IDisposable
    {
        private int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            lock (owner._sync) owner._busy = false;
        }
    }
}
