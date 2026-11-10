using Agendamentos.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class SignupCleanupWorker(IServiceScopeFactory scopes, IOptions<SignupOptions> options,
    SyntheticStagingActivity activity, TimeProvider clock, ILogger<SignupCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await activity.WaitForActivityAsync(stoppingToken);
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SignupCleanup>().ProcessAsync(50, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("A limpeza de cadastros sintéticos não pôde concluir o ciclo."); }
            try { await Task.Delay(TimeSpan.FromDays(1), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
