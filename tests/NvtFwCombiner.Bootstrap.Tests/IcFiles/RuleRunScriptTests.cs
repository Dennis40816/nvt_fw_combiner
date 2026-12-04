// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Exercises ordering, consent, failure custody and optional evidence through the actual rule service.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Pre changes the input copy, mapping adopts it, then post and global adopt each other's bytes.</summary>
    [Fact]
    public async Task RuleRunHandsBytesAcrossAllPhasesAndRetainsSkip()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        List<byte[]> before = [];
        List<string> phases = [];
        ScriptRunner runner = new(async (command, token) =>
        {
            before.Add(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), token));
            using JsonDocument protocol = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            phases.Add(protocol.RootElement.GetProperty("step").GetProperty("phase").GetString()!);
            await IncrementWorkAsync(command, token);
        });
        RuleFixture fixture = await RuleAsync(workspace, runner);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal(["pre", "post", "global"], phases);
        Assert.Equal([1], before[0]);
        Assert.Equal([2, .. new byte[31]], before[1]);
        Assert.Equal([3, .. new byte[31]], before[2]);
        Assert.Equal([4, .. new byte[31]], await ReadBytesAsync(completed.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Equal([1], await ReadBytesAsync(workspace.PathFor("input.bin"), TestContext.Current.CancellationToken));
        RuleRunScriptAudit audit = Assert.IsType<RuleRunScriptAudit>(completed.Report.UserScripts);
        Assert.Equal([UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.Ran,
            UserScriptSequenceDisposition.SkippedByRule], audit.Steps.Select(static step => step.Disposition));
        Assert.True(audit.ProcessedByUserScript);
        Assert.Equal(fixture.Skipped, audit.Steps[^1].Script);
        Assert.Equal("example.bin", completed.Report.OutputName);
        Assert.Equal(6, runner.Commands.Count);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
        Assert.False((await fixture.Approvals.ReadApprovalAsync(fixture.Pre.Sha256, TestContext.Current.CancellationToken)).Approved);
        Assert.False(File.Exists(workspace.PathFor("user/script-approvals.json")));
    }

    /// <summary>All applicable unapproved names and hashes are returned before processes or mapping.</summary>
    [Fact]
    public async Task RuleRunAggregatesScriptConsentBeforeExecution()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, allow: false);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.ConfirmationRequired required = Assert.IsType<RuleRunResult.ConfirmationRequired>(
            await service.RunAsync(fixture.Request with { ConfirmAll = true }, TestContext.Current.CancellationToken));

        Assert.Equal(["pre.py", "post.py", "global.py"], required.Confirmations.Select(static item => item.Subject));
        Assert.Equal([fixture.Pre.Sha256, fixture.Post.Sha256, fixture.Global.Sha256],
            required.Confirmations.Select(static item => item.Sha256));
        Assert.Empty(runner.Commands);
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
    }

    /// <summary>A failed second script keeps first-step evidence and preserves an existing destination.</summary>
    [Fact]
    public async Task FailedSecondScriptRetainsAuditAndOldOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(async (command, token) =>
        {
            using JsonDocument protocol = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            string phase = protocol.RootElement.GetProperty("step").GetProperty("phase").GetString()!;
            if (phase == "pre") { await IncrementWorkAsync(command, token); }
            else { File.Delete(Path.Combine(command.WorkingDirectory, "work.bin")); }
        });
        RuleFixture fixture = await RuleAsync(workspace, runner);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xAA, 0xBB]);

        RuleRunResult.Failed failed = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([0xAA, 0xBB], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal([UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.Failed,
            UserScriptSequenceDisposition.NotStarted, UserScriptSequenceDisposition.SkippedByRule],
            Assert.IsType<RuleRunScriptAudit>(failed.UserScripts).Steps.Select(static step => step.Disposition));
        Assert.Equal(4, runner.Commands.Count);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
        using JsonDocument report = JsonDocument.Parse(RunCliCommandHandler.Serialize(failed));
        Assert.True(report.RootElement.GetProperty("userScripts").GetProperty("processedByUserScript").GetBoolean());
    }

    /// <summary>A global append refuses publication while preserving mutation, input-copy and script evidence.</summary>
    [Fact]
    public async Task RuleRunGlobalAppendRetainsAuditAndPreservesDestination()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(async (command, token) =>
        {
            byte[] bytes = await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), token);
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), new ReadOnlyMemory<byte>([.. bytes, 0x77]), token);
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "inputs", "source.bin"), new ReadOnlyMemory<byte>([9]), token);
            await WriteResultAsync(command.WorkingDirectory, """{"warnings":[{"message":"Inspect the result."}]}""", token);
        });
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);

        RuleRunResult.Failed failed = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal("rule.script.script-failed", failed.Code);
        UserScriptSequenceAudit global = Assert.IsType<RuleRunScriptAudit>(failed.UserScripts).Steps[0];
        Assert.Equal([UserScriptWarningCode.Script, UserScriptWarningCode.LengthChanged,
            UserScriptWarningCode.OutsideWriteRange, UserScriptWarningCode.InputCopyChanged], global.Warnings.Select(static warning => warning.Code));
        Assert.Equal("Inspect the result.", global.Warnings[0].Message);
        Assert.Equal(32, global.OriginalLength);
        Assert.Equal(33, global.ResultLength);
        Assert.Equal([new UserScriptRange("work", 32, 33)], global.OutsideWriteRanges);
        Assert.Equal(1, RunCliCommandHandler.ExitCode(failed));
        Assert.Equal(2, runner.Commands.Count);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }

    /// <summary>No-script runs preserve complete bytes and complete report JSON, and use the same output name.</summary>
    [Fact]
    public async Task NoScriptRunKeepsBytesNameAndReport()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, globalScripts: false);
        using RuleRunService service = fixture.CreateService();
        RuleRunResult.Completed first = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        RuleRunResult.Completed second = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([1, .. new byte[31]], await ReadBytesAsync(first.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Equivalent(first.Report with { Generation = second.Report.Generation }, second.Report, strict: true);
        Assert.Equal(RunCliCommandHandler.Serialize(first), RunCliCommandHandler.Serialize(second));
        const string oldReport = """{"status":"completed","code":null,"subject":null,"output":"WORKSPACE/output/example.bin","sha256":"01d0fabd251fcbbe2b93b4b927b26ad2a1a99077152e45ded1e678afa45dbec5","confirmations":[],"issues":[],"usage":null,"evidence":[]}""";
        Assert.Equal(oldReport, RunCliCommandHandler.Serialize(first)
            .Replace(JsonEncodedText.Encode(workspace.Root).ToString(), "WORKSPACE", StringComparison.Ordinal)
            .Replace("\\\\", "/", StringComparison.Ordinal));
        Assert.Null(first.Report.UserScripts);
        Assert.Equal("example.bin", first.Report.OutputName);
        Assert.Empty(runner.Commands);
    }
}
