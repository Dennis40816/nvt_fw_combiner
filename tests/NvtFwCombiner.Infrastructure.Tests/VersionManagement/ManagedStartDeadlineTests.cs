using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using ManualTimeProvider = NvtFwCombiner.Application.Tests.VersionManagement.ManualTimeProvider;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Exercises the shared terminal-result boundary used by both managed process adapters.</summary>
public sealed class ManagedStartDeadlineTests
{
    /// <summary>Caller cancellation waits for pre-creation lease release before allowing retry.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallerCancellationBeforeCreationReleasesLeaseBeforeRethrowing(bool workerThrowsCancellation)
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        using SemaphoreSlim lease = new(1, 1);
        ManualTimeProvider time = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ManagedStartDeadline deadline = new(Timeout.InfiniteTimeSpan, caller.Token) { CleanupTime = time };
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            try
            {
                entered.SetResult();
                await release.Task;
                Assert.False(deadline.TryBeginCreation());
                return workerThrowsCancellation
                    ? throw new OperationCanceledException(deadline.Token)
                    : new(ManagedProcessStartOutcome.ReadyTimeout, null);
            }
            finally
            {
                _ = lease.Release();
            }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            caller.Cancel();
            await time.WaitForActiveTimerCountAsync(1).WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(start.IsCompleted);
            release.SetResult();

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await start.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            _ = lease.Release();
        }
        finally
        {
            _ = release.TrySetResult();
        }
    }

    /// <summary>An uncooperative pre-creation worker cannot delay caller cancellation without a bound.</summary>
    [Fact]
    public async Task CallerCancellationBeforeCreationIsBoundedAndRefusesLateCreation()
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        ManualTimeProvider time = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> creation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ManagedStartDeadline deadline = new(Timeout.InfiniteTimeSpan, caller.Token) { CleanupTime = time };
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            entered.SetResult();
            await release.Task;
            creation.SetResult(deadline.TryBeginCreation());
            return new(ManagedProcessStartOutcome.ReadyTimeout, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            caller.Cancel();
            await time.WaitForActiveTimerCountAsync(1).WaitAsync(TestContext.Current.CancellationToken);
            time.Advance(3 * ManagedProcessTermination.DefaultWaitTimeout);

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await start.WaitAsync(TestContext.Current.CancellationToken));
            release.SetResult();
            Assert.False(await creation.Task.WaitAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            _ = release.TrySetResult();
        }
    }

    /// <summary>The existing ten-second contract leaves no allowance after both termination waits.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanupAtBothWaitLimitsRemainsUnconfirmedWithoutAnOverheadAllowance(bool callerCancellation)
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        using CancellationTokenSource expiry = new();
        ManualTimeProvider time = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ManagedStartDeadline deadline = new(Timeout.InfiniteTimeSpan, caller.Token, expiry.Token) { CleanupTime = time };
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(deadline.TryBeginCreation());
            entered.SetResult();
            await release.Task;
            exited.SetResult();
            return new(ManagedProcessStartOutcome.ReadyTimeout, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            CancellationTokenSource cancellation = callerCancellation ? caller : expiry;
            cancellation.Cancel();
            await time.WaitForActiveTimerCountAsync(1).WaitAsync(TestContext.Current.CancellationToken);
            time.Advance(ManagedProcessTermination.DefaultWaitTimeout);
            time.Advance(ManagedProcessTermination.DefaultWaitTimeout);

            ManagedProcessStartResult result = await start.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(
                new ManagedProcessStartResult(ManagedProcessStartOutcome.TerminationUnconfirmed, null), result);
        }
        finally
        {
            _ = release.TrySetResult();
            await exited.Task.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Confirmed cleanup before the bound preserves its terminal result for either cancellation source.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmedCleanupBeforeLimitPreservesWorkerOutcome(bool callerCancellation)
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        using CancellationTokenSource expiry = new();
        ManualTimeProvider time = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ManagedStartDeadline deadline = new(Timeout.InfiniteTimeSpan, caller.Token, expiry.Token) { CleanupTime = time };
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(deadline.TryBeginCreation());
            entered.SetResult();
            await release.Task;
            exited.SetResult();
            return new(ManagedProcessStartOutcome.ReadyTimeout, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            CancellationTokenSource cancellation = callerCancellation ? caller : expiry;
            cancellation.Cancel();
            await time.WaitForActiveTimerCountAsync(1).WaitAsync(TestContext.Current.CancellationToken);
            time.Advance(ManagedProcessTermination.DefaultWaitTimeout);
            release.SetResult();

            ManagedProcessStartResult result = await start.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(
                new ManagedProcessStartResult(ManagedProcessStartOutcome.ReadyTimeout, null), result);
        }
        finally
        {
            _ = release.TrySetResult();
            await exited.Task.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>A timed-out pre-creation start releases its lease before fallback starts.</summary>
    [Fact]
    public async Task PreCreationTimeoutReleasesLeaseBeforeImmediateRollback()
    {
        using var expiry = new CancellationTokenSource();
        using var lease = new SemaphoreSlim(1, 1);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(
            TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken, expiry.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            try
            {
                entered.SetResult();
                await release.Task;
                deadline.Token.ThrowIfCancellationRequested();
                return new(ManagedProcessStartOutcome.Ready, null);
            }
            catch (OperationCanceledException)
            {
                return new(ManagedProcessStartOutcome.ReadyTimeout, null);
            }
            finally
            {
                _ = lease.Release();
            }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        TestContext.Current.CancellationToken);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            expiry.Cancel();
            // The fallback must never run while the first worker still owns the lease.
            Assert.False(start.IsCompleted);
            release.SetResult();
            ManagedProcessStartResult candidate = await start.WaitAsync(
                TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            Assert.Equal(ManagedProcessStartOutcome.ReadyTimeout, candidate.Outcome);
            ManagedProcessStartOutcome rollback = await lease.WaitAsync(0, TestContext.Current.CancellationToken)
                ? ManagedProcessStartOutcome.Ready
                : ManagedProcessStartOutcome.TerminationUnconfirmed;
            Assert.Equal(ManagedProcessStartOutcome.Ready, rollback);
            if (rollback == ManagedProcessStartOutcome.Ready)
            {
                _ = lease.Release();
            }
        }
        finally
        {
            _ = release.TrySetResult();
        }
    }

    /// <summary>Cancellation cannot hide an accepted child from its caller.</summary>
    [Fact]
    public async Task CallerCancellationDoesNotDiscardAlreadyAcceptedReady()
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(TimeSpan.FromSeconds(5), caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(deadline.TryBeginCreation());
            entered.SetResult();
            await release.Task;
            return new(ManagedProcessStartOutcome.Ready, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            caller.Cancel();
            release.SetResult();

            ManagedProcessStartResult result = await start.WaitAsync(
                TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            Assert.Equal(ManagedProcessStartOutcome.Ready, result.Outcome);
        }
        finally
        {
            _ = release.TrySetResult();
            _ = await start.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>A cancelled worker still propagates cancellation after it owns cleanup.</summary>
    [Fact]
    public async Task CallerCancellationPreservesWorkerCancellationAfterCreation()
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(TimeSpan.FromSeconds(5), caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(deadline.TryBeginCreation());
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, caller.Token);
            return new(ManagedProcessStartOutcome.Ready, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        caller.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await start.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
    }

    /// <summary>An unfinished native creation yields an existing fail-closed outcome.</summary>
    [Fact]
    public async Task CallerCancellationCannotWaitForeverForUnfinishedCreation()
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workerExited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(TimeSpan.FromSeconds(10), caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            try
            {
                Assert.True(deadline.TryBeginCreation());
                entered.SetResult();
                await release.Task;
                return new(ManagedProcessStartOutcome.ReadyTimeout, null);
            }
            finally
            {
                workerExited.SetResult();
            }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            caller.Cancel();

            ManagedProcessStartResult result = await start.WaitAsync(
                (2 * ManagedProcessTermination.DefaultWaitTimeout) + TimeSpan.FromSeconds(2),
                TestContext.Current.CancellationToken);
            Assert.Equal(ManagedProcessStartOutcome.TerminationUnconfirmed, result.Outcome);
        }
        finally
        {
            _ = release.TrySetResult();
            await workerExited.Task.WaitAsync(
                TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }
    }
}
