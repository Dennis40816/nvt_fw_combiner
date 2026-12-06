// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Failure and generation boundaries retain one publisher and one process owner.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Global and processor scripts without custody start no process and preserve the published destination.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonWindowsCustodyRefusesRuleRunWithoutPublication(bool global)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner,
            localScripts: !global, globalScripts: global, stagedFileCustody: false);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);

        RuleRunResult result = await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken);

        Assert.Empty(runner.Commands);
        RuleRunResult.Failed failed = Assert.IsType<RuleRunResult.Failed>(result);
        Assert.Equal("rule.script.script-failed", failed.Code);
        RuleRunScriptAudit audit = Assert.IsType<RuleRunScriptAudit>(failed.UserScripts);
        Assert.Equal(UserScriptFailureReason.StagingUnavailable, audit.Steps[0].FailureReason);
        Assert.Equal(UserScriptSequenceDisposition.Failed, audit.Steps[0].Disposition);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal(destination, Assert.Single(Directory.EnumerateFiles(workspace.PathFor("output"))));
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
    }

    /// <summary>Nonzero exits and timeouts never replace an existing output.</summary>
    [Theory]
    [InlineData(7, false)]
    [InlineData(0, true)]
    public async Task RuleRunScriptProcessFailurePreservesDestination(int exitCode, bool timedOut)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(result: new ExternalProcessResult(exitCode, timedOut, string.Empty, "failure"));
        RuleFixture fixture = await RuleAsync(workspace, runner);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);

        RuleRunResult.Failed failed = Assert.IsType<RuleRunResult.Failed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal(UserScriptSequenceDisposition.Failed, Assert.IsType<RuleRunScriptAudit>(failed.UserScripts).Steps[0].Disposition);
        Assert.Equal(2, runner.Commands.Count);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }

    /// <summary>Superseding a run cancels its active script and starts no subsequent process or publication.</summary>
    [Fact]
    public async Task SupersededRuleRunStopsBeforeTheNextProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ScriptRunner runner = new(async (_, token) =>
        {
            entered.SetResult();
            await held.Task.WaitAsync(token);
        });
        RuleFixture fixture = await RuleAsync(workspace, runner);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);
        Task<RuleRunResult> first = service.RunAsync(fixture.Request, TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);

        RuleRunResult second = await service.RunAsync(fixture.Request with { AllowedScriptHashes = [] }, TestContext.Current.CancellationToken);
        RuleRunResult.Cancelled superseded = Assert.IsType<RuleRunResult.Cancelled>(await first.WaitAsync(TestContext.Current.CancellationToken));

        _ = Assert.IsType<RuleRunResult.ConfirmationRequired>(second);
        Assert.Equal("rule.run.superseded", superseded.Code);
        Assert.Equal([UserScriptSequenceDisposition.Cancelled, UserScriptSequenceDisposition.NotStarted,
            UserScriptSequenceDisposition.NotStarted, UserScriptSequenceDisposition.SkippedByRule],
            Assert.IsType<RuleRunScriptAudit>(superseded.UserScripts).Steps.Select(static step => step.Disposition));
        Assert.Equal(2, runner.Commands.Count);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }

    /// <summary>A missing interpreter produces no process and cannot publish output.</summary>
    [Fact]
    public async Task RuleRunMissingInterpreterPreservesDestination()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, findExecutable: static _ => null);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptFailureReason.MissingInterpreter, Assert.IsType<RuleRunScriptAudit>(result.UserScripts).Steps[0].FailureReason);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Empty(runner.Commands);
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
    }
}
