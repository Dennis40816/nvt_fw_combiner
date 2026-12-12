using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Read-only startup observation and cancellation.</summary>
public sealed partial class ManagedLauncherEntryCoordinatorTests
{
    /// <summary>Slow read-only observation cannot consume the subsequent Bootstrap admission budget.</summary>
    [Fact]
    public async Task SlowHealthObservationShowsProgressAndStillLaunches()
    {
        string root = Root("slow-health");
        ManualTimeProvider time = new();
        PendingRootProbe roots = new();
        RecordingBootstrapHandoff handoff = new(ImmutableBootstrapCompletionOutcome.Ready);
        ManagedLauncherEntryCoordinator coordinator = Create(
            root, new EntryStateStore(BoundState(root)), roots, handoff,
            timeProvider: time);

        int hints = 0;
        Task<ManagedLauncherEntryResult> running = coordinator.RunAsync(
            TestContext.Current.CancellationToken, () => hints++).AsTask();
        await roots.Entered.WaitAsync(TestContext.Current.CancellationToken);
        time.Advance(TimeSpan.FromMilliseconds(249));
        Assert.Equal(0, hints);
        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, hints);
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.False(running.IsCompleted);
        Assert.Equal(1, hints);
        Assert.Equal(0, handoff.StartCount);
        roots.Complete();

        Assert.Equal(ManagedLauncherEntryOutcome.LaunchInstalled, (await running).Outcome);
        Assert.Equal(1, handoff.StartCount);
    }

    /// <summary>In-flight caller cancellation remains cancellation, not health failure.</summary>
    [Fact]
    public async Task InFlightCallerCancellationIsNotConvertedIntoHealthFailure()
    {
        string root = Root("in-flight-cancel");
        using CancellationTokenSource cancellation = new();
        PendingRootProbe roots = new();
        RecordingBootstrapHandoff handoff = new(ImmutableBootstrapCompletionOutcome.Ready);
        ManagedLauncherEntryCoordinator coordinator = Create(
            root,
            new EntryStateStore(BoundState(root)),
            roots,
            handoff);

        Task<ManagedLauncherEntryResult> running = coordinator.RunAsync(cancellation.Token).AsTask();
        await roots.Entered.WaitAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        roots.Complete();
        await roots.Returned.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, handoff.StartCount);
    }

    private sealed class PendingRootProbe : IManagedInstallationRootProbe
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _returned = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Entered => _entered.Task;
        internal Task Returned => _returned.Task;

        internal void Complete()
        {
            _released.SetResult();
        }

        public async ValueTask<ManagedInstallationRootObservation> ObserveAsync(
            string managedRoot,
            CancellationToken cancellationToken)
        {
            _entered.SetResult();
            await _released.Task.ConfigureAwait(false);
            _returned.SetResult();
            return new(ManagedInstallationRootStatus.Present);
        }
    }
}
