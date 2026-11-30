// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Run identity isolates process instances and abandoned staging directories.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>A killed run's directory is neither reused nor removed by the next run.</summary>
    [Fact]
    public async Task RuleRunDoesNotReuseOrCleanAnOlderRunDirectory()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string marker = workspace.Write("staging/rule-1-0/abandoned.bin", [0xA5]);
        string previousMarker = workspace.Write("staging/rule-build-0-11111111111111111111111111111111-0/abandoned.bin", [0x5A]);
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false,
            createRunNonce: static () => Guid.Parse("22222222-2222-2222-2222-222222222222"));
        using RuleRunService service = fixture.CreateService();

        _ = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([0xA5], await ReadBytesAsync(marker, TestContext.Current.CancellationToken));
        Assert.Equal([0x5A], await ReadBytesAsync(previousMarker, TestContext.Current.CancellationToken));
        Assert.Equal("rule-build-0-22222222222222222222222222222222-0", Path.GetFileName(runner.Commands[1].WorkingDirectory));
        Assert.Equal(2, Directory.EnumerateDirectories(workspace.PathFor("staging")).Count());
    }

    /// <summary>Independent services can both be generation one on the same staging root.</summary>
    [Fact]
    public async Task TwoRuleRunServicesUseDistinctStagingOnOneRoot()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ScriptRunner firstRunner = new(async (_, token) =>
        {
            entered.SetResult();
            await resume.Task.WaitAsync(token);
        });
        ScriptRunner secondRunner = new();
        RuleFixture firstFixture = await RuleAsync(workspace, firstRunner, localScripts: false,
            createRunNonce: static () => Guid.Parse("11111111-1111-1111-1111-111111111111"));
        RuleFixture secondFixture = await RuleAsync(workspace, secondRunner, localScripts: false,
            createRunNonce: static () => Guid.Parse("22222222-2222-2222-2222-222222222222"));
        using RuleRunService firstService = firstFixture.CreateService();
        using RuleRunService secondService = secondFixture.CreateService();
        Task<RuleRunResult> first = firstService.RunAsync(firstFixture.Request, TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            RuleRunResult.Completed second = Assert.IsType<RuleRunResult.Completed>(
                await secondService.RunAsync(secondFixture.Request, TestContext.Current.CancellationToken));

            Assert.Equal(1, second.Report.Generation);
            Assert.NotEqual(firstRunner.Commands[1].WorkingDirectory, secondRunner.Commands[1].WorkingDirectory);
            Assert.True(Directory.Exists(firstRunner.Commands[1].WorkingDirectory));
        }
        finally
        {
            resume.SetResult();
        }
        Assert.Equal(1, Assert.IsType<RuleRunResult.Completed>(await first.WaitAsync(TestContext.Current.CancellationToken)).Report.Generation);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }
}
