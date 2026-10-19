namespace Agendamentos.Api.Configuration;

public sealed class SyntheticStagingActivity
{
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(1);
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private DateTimeOffset lastActivity;
    private TaskCompletionSource<bool> activitySignal = NewSignal();

    public SyntheticStagingActivity(TimeProvider clock, bool enabled)
    {
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        Enabled = enabled;
        lastActivity = clock.GetUtcNow();
    }

    public bool Enabled { get; }

    public void RecordActivity()
    {
        if (!Enabled) return;

        TaskCompletionSource<bool> previousSignal;
        lock (gate)
        {
            lastActivity = clock.GetUtcNow();
            previousSignal = activitySignal;
            activitySignal = NewSignal();
        }

        previousSignal.TrySetResult(true);
    }

    public Task WaitForActivityAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enabled) return Task.CompletedTask;

        Task signal;
        lock (gate)
        {
            if (clock.GetUtcNow() - lastActivity <= IdleTimeout)
                return Task.CompletedTask;
            signal = activitySignal.Task;
        }

        return signal.WaitAsync(cancellationToken);
    }

    private static TaskCompletionSource<bool> NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
