// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;

namespace NvtFwCombiner.Application.Tests.RuleRun;

/// <summary>Signal-driven service lifetime regressions, without timing assertions.</summary>
public sealed partial class RuleRunServiceTests
{
    /// <summary>An old cancellation observer cannot fail the newly adopted run.</summary>
    [Fact]
    public async Task ThrowingOldCancellationObserverDoesNotFailReplacement()
    {
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource observerCalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RuleRunFakeStages stages = new()
        {
            BeforeStepAsync = async (context, stage, token) =>
            {
                if (context.Generation.Value == 1 && stage == "execute")
                {
                    using CancellationTokenRegistration observer = token.Register(() =>
                    {
                        observerCalled.SetResult();
                        throw new InvalidOperationException("Old observer failed.");
                    });
                    entered.SetResult();
                    await held.Task.WaitAsync(TestContext.Current.CancellationToken);
                }
            },
        };
        using RuleRunService service = new(stages, new ManualTimeProvider());
        Task<RuleRunResult> first = service.RunAsync(Request(), TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);

        try
        {
            RuleRunResult second = await service.RunAsync(Request(), TestContext.Current.CancellationToken);

            _ = Assert.IsType<RuleRunResult.Completed>(second);
            Assert.True(observerCalled.Task.IsCompletedSuccessfully);
        }
        finally
        {
            held.SetResult();
        }
        Assert.Equal("rule.run.superseded", Assert.IsType<RuleRunResult.Cancelled>(
            await first.WaitAsync(TestContext.Current.CancellationToken)).Code);
        Assert.Equal(1, stages.Publications);
    }

    /// <summary>A caller cancelled at adoption completes while the other publication remains held.</summary>
    [Fact]
    public async Task CancelledCallerDoesNotWaitForAnotherPublication()
    {
        RuleRunFakeStages stages = new() { PauseAt = "publish" };
        using RuleRunService service = new(stages, new ManualTimeProvider());
        Task<RuleRunResult> publisher = service.RunAsync(Request(), TestContext.Current.CancellationToken).AsTask();
        await stages.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task<RuleRunResult> waiter = service.RunAsync(Request(), cancellation.Token).AsTask();
        try
        {
            cancellation.Cancel();
            RuleRunResult result = await waiter.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal("rule.run.cancelled", Assert.IsType<RuleRunResult.Cancelled>(result).Code);
            Assert.False(publisher.IsCompleted);
        }
        finally
        {
            stages.Resume.SetResult();
        }
        _ = Assert.IsType<RuleRunResult.Completed>(await publisher.WaitAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Disposal during execution retires resources after the accepted run returns its result.</summary>
    [Fact]
    public async Task DisposalDuringRunDoesNotReplaceItsResult()
    {
        RuleRunFakeStages stages = new() { PauseAt = "execute" };
        using RuleRunService service = new(stages, new ManualTimeProvider());
        Task<RuleRunResult> pending = service.RunAsync(Request(), TestContext.Current.CancellationToken).AsTask();
        await stages.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);

        service.Dispose();
        stages.Resume.SetResult();
        RuleRunResult result = await pending.WaitAsync(TestContext.Current.CancellationToken);

        _ = Assert.IsType<RuleRunResult.Completed>(result);
        Assert.Equal(1, stages.Publications);
        Assert.Equal("rule.run.disposed", Assert.IsType<RuleRunResult.Blocked>(
            await service.RunAsync(Request(), TestContext.Current.CancellationToken)).Code);
    }

    /// <summary>A malformed null grant collection is a typed refusal before any stage.</summary>
    [Fact]
    public async Task NullAllowedHashesAreTypedRefusal()
    {
        RuleRunFakeStages stages = new();
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult result = await service.RunAsync(Request() with { AllowedScriptHashes = null! }, TestContext.Current.CancellationToken);

        Assert.Equal(new RuleRunResult.Blocked("rule.script.hash-invalid", "allow-script"), result);
        Assert.Empty(stages.Calls);
        Assert.Equal(0, stages.Publications);
    }
}
