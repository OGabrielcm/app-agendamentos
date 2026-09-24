using System.Collections.Concurrent;
using Agendamentos.Api.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Agendamentos.IntegrationTests;

internal sealed class SafeApiErrorDiagnostics : ILogger<ApiExceptionHandler>
{
    private readonly ConcurrentQueue<string> _codes = new();
    private readonly ConcurrentQueue<string> _formatted = new();

    public string Codes => string.Join(" | ", _codes);
    public string Formatted => string.Join(" | ", _formatted);

    public void Register(IServiceCollection services) =>
        services.AddSingleton<ILogger<ApiExceptionHandler>>(this);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        var fields = state as IEnumerable<KeyValuePair<string, object?>>;
        var type = fields?.FirstOrDefault(x => x.Key == "ExceptionType").Value?.ToString() ?? "unknown";
        var sqlState = fields?.FirstOrDefault(x => x.Key == "SqlState").Value?.ToString() ?? "none";
        _codes.Enqueue($"exception={type},sqlstate={sqlState}");
        _formatted.Enqueue(formatter(state, exception));
    }
}
