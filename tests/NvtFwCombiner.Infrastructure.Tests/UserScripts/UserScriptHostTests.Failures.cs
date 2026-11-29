// Copyright (c) 2026. All rights reserved.

using System.ComponentModel;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Failure custody and explicit approval regression cases for the staged user-script host.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>A result directory is unreadable result data rather than an omitted result file.</summary>
    [Fact]
    public async Task ResultDirectoryCannotBeTreatedAsMissingResult()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) =>
        {
            token.ThrowIfCancellationRequested();
            _ = Directory.CreateDirectory(Path.Combine(command.WorkingDirectory, "result.json"));
            return ValueTask.CompletedTask;
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.UnreadableResult, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
    }

    /// <summary>Deleting work.bin makes output unusable without exposing the initial bytes as a result.</summary>
    [Fact]
    public async Task MissingWorkFileCannotSupplyOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) =>
        {
            token.ThrowIfCancellationRequested();
            File.Delete(Path.Combine(command.WorkingDirectory, "work.bin"));
            return ValueTask.CompletedTask;
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.UnreadableOutput, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
    }

    /// <summary>A missing input copy is ignored and reported like a changed copy.</summary>
    [Fact]
    public async Task DeletedInputCopyIsIgnoredAndReported()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) =>
        {
            token.ThrowIfCancellationRequested();
            File.Delete(Path.Combine(command.WorkingDirectory, "inputs", "dp.bin"));
            return ValueTask.CompletedTask;
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(new byte[8], outcome.OutputBytes.ToArray());
        Assert.Equal(["dp"], Assert.IsType<UserScriptMutationAudit>(outcome.Mutation).ChangedInputSlots);
        Assert.Equal(UserScriptWarningCode.InputCopyChanged, Assert.Single(outcome.Warnings).Code);
    }

    /// <summary>A caller-owned existing staging folder is preserved when acquisition fails.</summary>
    [Fact]
    public async Task ExistingStagingIsNeverDeletedByFailedAcquisition()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        string sentinel = workspace.Write("staging/script-test/sentinel.bin", [7, 8]);
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.StagingUnavailable, outcome.FailureReason);
        Assert.Empty(runner.Commands);
        Assert.Equal([7, 8], await ReadBytesAsync(sentinel, TestContext.Current.CancellationToken));
    }

    /// <summary>Explicit approval of the exact content allows execution without an implicit store write.</summary>
    [Fact]
    public async Task ApprovedHashCanExecute()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ApprovalStore approvals = new(false);
        UserScriptRequest request = CreateRequest();
        await approvals.ApproveAsync(request.Script.Sha256, TestContext.Current.CancellationToken);
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner, approvals);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(2, runner.Commands.Count);
        UserScriptExecutionAudit audit = Assert.IsType<UserScriptExecutionAudit>(outcome.Execution);
        Assert.Equal(123, audit.Parameters.GetProperty("value").GetInt32());
        Assert.Equal(UserScriptPhase.Post, audit.Phase);
        Assert.Equal(TimeSpan.Zero, audit.Duration);
        Assert.Equal(TimeSpan.FromSeconds(60), runner.Commands[1].Timeout);
    }

    /// <summary>OS launch errors distinguish a vanished interpreter from a blocked executable.</summary>
    [Theory]
    [InlineData(2, UserScriptFailureReason.MissingInterpreter)]
    [InlineData(3, UserScriptFailureReason.MissingInterpreter)]
    [InlineData(5, UserScriptFailureReason.ProcessUnavailable)]
    public async Task ProcessStartFailureIsTyped(int nativeError, UserScriptFailureReason reason)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new(startFailure: new ExternalProcessStartFailedException(new Win32Exception(nativeError)));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(reason, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging", "script-test")));
    }

    /// <summary>Caller cancellation propagates without a usable outcome or a process start.</summary>
    [Fact]
    public async Task CancellationBeforeExecutionStartsNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptRequest request = CreateRequest();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => host.RunUserScriptAsync(request, cancellation.Token).AsTask());

        Assert.Empty(runner.Commands);
    }

    /// <summary>Failed interpreter probes prevent script execution and output import.</summary>
    [Theory]
    [InlineData(true, 0, ExternalProcessCleanup.Complete, UserScriptFailureReason.Timeout)]
    [InlineData(false, 7, ExternalProcessCleanup.Complete, UserScriptFailureReason.NonZeroExit)]
    [InlineData(false, 0, ExternalProcessCleanup.OutputStreamHeldOpen, UserScriptFailureReason.CleanupIncomplete)]
    public async Task FailedVersionProbeNeverRunsScript(bool timedOut, int exitCode, ExternalProcessCleanup cleanup, UserScriptFailureReason reason)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new(
            action: (_, _) => throw new InvalidOperationException("Script must not run after a failed probe."),
            versionResult: new(exitCode, timedOut, "version", string.Empty) { Cleanup = cleanup });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(reason, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        _ = Assert.Single(runner.Commands);
    }

    /// <summary>An empty version response is not fabricated into a successful interpreter observation.</summary>
    [Fact]
    public async Task EmptyVersionProbeIsUnusable()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new(versionResult: new(0, false, string.Empty, string.Empty));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.ProcessUnavailable, outcome.FailureReason);
        _ = Assert.Single(runner.Commands);
    }

    /// <summary>Linked protocol files are rejected; linked input copies are ignored and reported.</summary>
    [Theory]
    [InlineData("result.json", true, UserScriptOutcomeKind.Unusable, UserScriptFailureReason.UnreadableResult)]
    [InlineData("result.json", false, UserScriptOutcomeKind.Unusable, UserScriptFailureReason.UnreadableResult)]
    [InlineData("work.bin", true, UserScriptOutcomeKind.Unusable, UserScriptFailureReason.UnreadableOutput)]
    [InlineData("inputs/dp.bin", true, UserScriptOutcomeKind.Usable, null)]
    public async Task LinkedFilesCannotSupplyProtocolOutput(string relativePath, bool targetExists, UserScriptOutcomeKind kind, UserScriptFailureReason? reason)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] targetBytes = relativePath == "result.json" ? [0x7B, 0x7D] : [9];
        string target = workspace.Write("link-target.bin", targetBytes);
        ScriptRunner runner = new((command, token) =>
        {
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(command.WorkingDirectory, relativePath);
            File.Delete(path);
            string linkTarget = targetExists ? target : Path.Combine(workspace.Root, "absent.bin");
            CreateSymbolicLinkOrSkip(() =>
            {
                _ = File.CreateSymbolicLink(path, linkTarget);
            });

            return ValueTask.CompletedTask;
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(kind, outcome.Kind);
        Assert.Equal(reason, outcome.FailureReason);
        Assert.Equal(targetBytes, await ReadBytesAsync(target, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation during a staged invocation propagates and releases the owned staging directory.</summary>
    [Fact]
    public async Task CancellationDuringScriptReleasesStaging()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ScriptRunner runner = new(async (command, token) =>
        {
            Assert.Equal("request.json", command.Arguments[^1]);
            _ = entered.TrySetResult();
            await pending.Task.WaitAsync(token);
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        Task<UserScriptOutcome> execution = host.RunUserScriptAsync(CreateRequest(), cancellation.Token).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);

        await cancellation.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);

        Assert.Equal(2, runner.Commands.Count);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging", "script-test")));
    }

    /// <summary>A replaced inputs directory never supplies adopted input bytes.</summary>
    [Fact]
    public async Task LinkedInputDirectoryIsIgnoredWithWarning()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        string target = workspace.Write("outside-inputs/dp.bin", [9]);
        string targetDirectory = Path.GetDirectoryName(target) ?? throw new InvalidOperationException("Missing fixture directory.");
        ScriptRunner runner = new((command, token) =>
        {
            token.ThrowIfCancellationRequested();
            string inputs = Path.Combine(command.WorkingDirectory, "inputs");
            File.Delete(Path.Combine(inputs, "dp.bin"));
            Directory.Delete(inputs);
            CreateSymbolicLinkOrSkip(() =>
            {
                _ = Directory.CreateSymbolicLink(inputs, targetDirectory);
            });
            return ValueTask.CompletedTask;
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(new byte[8], outcome.OutputBytes.ToArray());
        Assert.Equal(["dp"], Assert.IsType<UserScriptMutationAudit>(outcome.Mutation).ChangedInputSlots);
        Assert.Equal(UserScriptWarningCode.InputCopyChanged, Assert.Single(outcome.Warnings).Code);
        Assert.Equal([9], await ReadBytesAsync(target, TestContext.Current.CancellationToken));
    }
}
