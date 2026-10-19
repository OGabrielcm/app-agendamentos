using Agendamentos.Api.Configuration;

namespace Agendamentos.UnitTests;

public sealed class SyntheticStagingActivityTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 19, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Disabled_activity_never_waits()
    {
        var clock = new ManualTimeProvider(Start);
        var activity = new SyntheticStagingActivity(clock, false);
        clock.Advance(TimeSpan.FromDays(1));

        Assert.True(activity.WaitForActivityAsync(CancellationToken.None).IsCompletedSuccessfully);
        activity.RecordActivity();
        Assert.True(activity.WaitForActivityAsync(CancellationToken.None).IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Startup_is_active_and_waiting_starts_only_after_one_minute_idle()
    {
        var clock = new ManualTimeProvider(Start);
        var activity = new SyntheticStagingActivity(clock, true);

        Assert.True(activity.WaitForActivityAsync(CancellationToken.None).IsCompletedSuccessfully);
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(activity.WaitForActivityAsync(CancellationToken.None).IsCompletedSuccessfully);

        clock.Advance(TimeSpan.FromTicks(1));
        var waiting = activity.WaitForActivityAsync(CancellationToken.None);
        Assert.False(waiting.IsCompleted);

        activity.RecordActivity();

        await waiting;
    }

    [Fact]
    public async Task Activity_wakes_all_waiters_and_one_waiter_can_cancel_independently()
    {
        var clock = new ManualTimeProvider(Start);
        var activity = new SyntheticStagingActivity(clock, true);
        clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromTicks(1));
        using var cancellation = new CancellationTokenSource();

        var cancelledWaiter = activity.WaitForActivityAsync(cancellation.Token);
        var firstWaiter = activity.WaitForActivityAsync(CancellationToken.None);
        var secondWaiter = activity.WaitForActivityAsync(CancellationToken.None);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await cancelledWaiter);
        Assert.False(firstWaiter.IsCompleted);
        Assert.False(secondWaiter.IsCompleted);

        activity.RecordActivity();

        await Task.WhenAll(firstWaiter, secondWaiter);
    }

    [Fact]
    public async Task Activity_resets_the_idle_window_for_later_waits()
    {
        var clock = new ManualTimeProvider(Start);
        var activity = new SyntheticStagingActivity(clock, true);
        clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromTicks(1));
        var firstWaiter = activity.WaitForActivityAsync(CancellationToken.None);

        activity.RecordActivity();
        await firstWaiter;

        Assert.True(activity.WaitForActivityAsync(CancellationToken.None).IsCompletedSuccessfully);
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(activity.WaitForActivityAsync(CancellationToken.None).IsCompletedSuccessfully);
        clock.Advance(TimeSpan.FromTicks(1));
        var nextIdleWaiter = activity.WaitForActivityAsync(CancellationToken.None);
        Assert.False(nextIdleWaiter.IsCompleted);

        activity.RecordActivity();

        await nextIdleWaiter;
    }

    private sealed class ManualTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset current = initial;

        public override DateTimeOffset GetUtcNow() => current;

        public void Advance(TimeSpan elapsed) => current = current.Add(elapsed);
    }
}
