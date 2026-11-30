// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;

namespace NvtFwCombiner.Application.Tests.RuleRun;

/// <summary>Exercises the staged use case without firmware or filesystem policy fakes.</summary>
public sealed partial class RuleRunServiceTests
{
    /// <summary>All stages, including the publication boundary.</summary>
    public static TheoryData<string> Stages => [.. RuleRunFakeStages.StageNames];

    /// <summary>A completed run prepares the report before exactly one publication.</summary>
    [Fact]
    public async Task RunsStagesInOrderWithOneGenerationAndPublication()
    {
        RuleRunFakeStages stages = new();
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(Request(), CancellationToken.None));

        Assert.Equal(RuleRunFakeStages.StageNames, stages.Calls);
        Assert.Equal(1, stages.Publications);
        Assert.Equal(1, result.Report.Generation);
        Assert.Equal("output.bin", result.Receipt.OutputFileName);
    }

    /// <summary>A failure retains its stage code and cannot publish output.</summary>
    [Theory]
    [MemberData(nameof(Stages))]
    public async Task EveryStageFailureRetainsItsCodeWithoutPublication(string stage)
    {
        RuleRunFakeStages stages = new() { FailAt = stage };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(Request(), CancellationToken.None));

        Assert.Equal("test." + stage + ".failed", result.Code);
        Assert.Equal(stage, result.Subject);
        Assert.Equal(0, stages.Publications);
        Assert.Equal(RuleRunFakeStages.StageNames[..(Array.IndexOf(RuleRunFakeStages.StageNames, stage) + 1)], stages.Calls);
    }

    /// <summary>Cancellation in any stage prevents a receipt and publication.</summary>
    [Theory]
    [MemberData(nameof(Stages))]
    public async Task EveryStageCancellationPreventsPublication(string stage)
    {
        using CancellationTokenSource cancellation = new();
        RuleRunFakeStages stages = new() { CancelAt = stage, Cancellation = cancellation };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult result = await service.RunAsync(Request(), cancellation.Token);

        _ = Assert.IsType<RuleRunResult.Cancelled>(result);
        Assert.Equal(0, stages.Publications);
    }

    /// <summary>A miscorrelated stage result is discarded before the next stage.</summary>
    [Theory]
    [InlineData("resolve")]
    [InlineData("bind")]
    [InlineData("admission")]
    [InlineData("compile")]
    [InlineData("execute")]
    [InlineData("check")]
    [InlineData("name")]
    [InlineData("report")]
    [InlineData("publish")]
    public async Task DropsMismatchedGeneration(string stage)
    {
        RuleRunFakeStages stages = new() { StaleAt = stage };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult.Cancelled result = Assert.IsType<RuleRunResult.Cancelled>(await service.RunAsync(Request(), CancellationToken.None));

        Assert.Equal("rule.run.superseded", result.Code);
        Assert.Equal(0, stages.Publications);
    }

    /// <summary>A late completion from the first run cannot overwrite the second run.</summary>
    [Fact]
    public async Task SupersededRunCannotPublishAfterNewRunCompletes()
    {
        RuleRunFakeStages stages = new() { PauseAt = "execute" };
        using RuleRunService service = new(stages, new ManualTimeProvider());
        Task<RuleRunResult> first = service.RunAsync(Request(), CancellationToken.None).AsTask();
        await stages.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);

        RuleRunResult.Completed second = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(Request(), CancellationToken.None));
        stages.Resume.SetResult();
        RuleRunResult.Cancelled stale = Assert.IsType<RuleRunResult.Cancelled>(await first.WaitAsync(TestContext.Current.CancellationToken));

        Assert.Equal("rule.run.superseded", stale.Code);
        Assert.Equal(2, second.Report.Generation);
        Assert.Equal(1, stages.Publications);
    }

    /// <summary>All unresolved confirmations are returned together before compile or execute.</summary>
    [Fact]
    public async Task AggregatesAllMissingConfirmations()
    {
        RuleRunFakeStages stages = new() { Confirmations = [new("first", "one"), new("second", "two"), new("third", "three")] };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult.ConfirmationRequired result = Assert.IsType<RuleRunResult.ConfirmationRequired>(await service.RunAsync(
            Request() with { Confirmations = ImmutableHashSet.Create(StringComparer.Ordinal, "second") }, CancellationToken.None));

        Assert.Equal([new RuleRunConfirmation("first", "one"), new RuleRunConfirmation("third", "three")], result.Confirmations);
        Assert.Equal(["resolve", "bind", "admission"], stages.Calls);
        Assert.Equal(0, stages.Publications);
    }

    /// <summary>Explicit all-confirmation consent allows one complete run.</summary>
    [Fact]
    public async Task ConfirmAllAcceptsTheAggregatedSet()
    {
        RuleRunFakeStages stages = new() { Confirmations = [new("first", "one"), new("second", "two")] };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult result = await service.RunAsync(Request() with { ConfirmAll = true }, CancellationToken.None);

        _ = Assert.IsType<RuleRunResult.Completed>(result);
        Assert.Equal(1, stages.Publications);
    }

    /// <summary>The Application check outcome is terminal before naming and publication.</summary>
    [Fact]
    public async Task CheckPolicyBlockerPreventsPublication()
    {
        RuleRunFakeStages stages = new() { CheckBlocker = new RuleRunResult.Blocked("check-code", "region") };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult result = await service.RunAsync(Request(), CancellationToken.None);

        Assert.Equal(stages.CheckBlocker, result);
        Assert.Equal(["resolve", "bind", "admission", "compile", "execute", "check"], stages.Calls);
        Assert.Equal(0, stages.Publications);
    }

    /// <summary>A correlated committed receipt survives cancellation after the publication boundary.</summary>
    [Fact]
    public async Task LateCancellationCannotEraseCommittedReceipt()
    {
        using CancellationTokenSource cancellation = new();
        RuleRunFakeStages stages = new() { Cancellation = cancellation, CancelAfterPublication = true };
        using RuleRunService service = new(stages, new ManualTimeProvider());

        RuleRunResult result = await service.RunAsync(Request(), cancellation.Token);

        _ = Assert.IsType<RuleRunResult.Completed>(result);
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal(1, stages.Publications);
    }

    private static RuleRunRequest Request()
    {
        return new RuleRunRequest(new RuleReference.SavedFile("rule.yaml"), [], []);
    }
}
