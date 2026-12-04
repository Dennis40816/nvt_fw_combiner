// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Exercises the user-script protocol with staged I/O and a fake process runner, without installed interpreters.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>A timed-out process supplies no usable output and retains a bounded stderr tail.</summary>
    [Fact]
    public async Task TimeoutDiscardsOutputAndRetainsStandardErrorTail()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new(result: new(-1, true, string.Empty, new string('x', 5000) + "tail"));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(UserScriptFailureReason.Timeout, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        UserScriptExecutionAudit audit = Assert.IsType<UserScriptExecutionAudit>(outcome.Execution);
        Assert.Equal(new string('x', 4092) + "tail", audit.StandardErrorTail);
        Assert.Equal(4096, Encoding.UTF8.GetByteCount(audit.StandardErrorTail));
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging", "script-test")));
    }

    /// <summary>Exit and cleanup failures remain typed unusable outcomes.</summary>
    [Theory]
    [InlineData(7, ExternalProcessCleanup.Complete, UserScriptFailureReason.NonZeroExit)]
    [InlineData(0, ExternalProcessCleanup.OutputStreamHeldOpen, UserScriptFailureReason.CleanupIncomplete)]
    [InlineData(0, ExternalProcessCleanup.TerminationUnconfirmed, UserScriptFailureReason.CleanupIncomplete)]
    [InlineData(0, ExternalProcessCleanup.OutputReadFailed, UserScriptFailureReason.CleanupIncomplete)]
    public async Task ProcessFailureNeverImportsOutput(int exitCode, ExternalProcessCleanup cleanup, UserScriptFailureReason reason)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new(result: new(exitCode, false, string.Empty, "failure") { Cleanup = cleanup });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(reason, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.Empty(outcome.Warnings);
        Assert.Null(outcome.Mutation);
    }

    /// <summary>Missing interpreters fail before staging and before any runner call.</summary>
    [Fact]
    public async Task MissingInterpreterHasTypedOutcomeWithoutStartingProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner, findExecutable: _ => null);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.MissingInterpreter, outcome.FailureReason);
        Assert.Empty(runner.Commands);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging")));
    }

    /// <summary>A contiguous mutation crossing allowed spans reports only the exact uncovered portions.</summary>
    [Fact]
    public async Task OutsideRangeWriteIsRefusedWithExactWarningRanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] expected = [0, 1, 1, 1, 1, 1, 1, 1];
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), expected, token));
        UserScriptRequest request = CreateRequest([new("work", 2, 4), new("work", 6, 7)]);
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, outcome.FailureReason);
        Assert.Equal([new UserScriptRange("work", 1, 8)], outcome.Mutation?.ChangedRanges);
        Assert.Equal([new UserScriptRange("work", 1, 2), new("work", 4, 6), new("work", 7, 8)], outcome.Mutation?.OutsideWriteRanges);
        Assert.Equal(outcome.Mutation?.OutsideWriteRanges, outcome.Warnings.Select(warning => warning.Range));
        Assert.All(outcome.Warnings, warning => Assert.Equal(UserScriptWarningCode.OutsideWriteRange, warning.Code));
        Assert.Equal(new byte[8], request.WorkBytes.ToArray());
    }

    /// <summary>Both growth and shrinkage retain the actual result and independently audit the changed tail.</summary>
    [Theory]
    [InlineData(UserScriptPhase.Pre, 5, 5, 8)]
    [InlineData(UserScriptPhase.Pre, 10, 8, 10)]
    [InlineData(UserScriptPhase.Pre, 0, 0, 8)]
    [InlineData(UserScriptPhase.Post, 5, 5, 8)]
    [InlineData(UserScriptPhase.Post, 10, 8, 10)]
    [InlineData(UserScriptPhase.Post, 0, 0, 8)]
    public async Task LengthChangeAdoptsActualBytesWithWarning(UserScriptPhase phase, int finalLength, long changedStart, long changedEnd)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] expected = new byte[finalLength];
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), expected, token));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(phase: phase), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(expected, outcome.OutputBytes.ToArray());
        Assert.Contains(outcome.Warnings, warning => warning.Code == UserScriptWarningCode.LengthChanged);
        Assert.Equal([new UserScriptRange("work", changedStart, changedEnd)], outcome.Mutation?.ChangedRanges);
    }

    /// <summary>Global writes at the inclusive start and final included byte stay within the compiled allowance.</summary>
    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(2, 2)]
    public async Task GlobalInsideBoundaryIsUsable(int start, int count)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] expected = new byte[8];
        expected.AsSpan(start, count).Fill(1);
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), expected, token));
        UserScriptRequest request = CreateRequest([new("work", 2, 4)], phase: UserScriptPhase.Global);

        UserScriptOutcome outcome = await CreateHost(workspace, runner).RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(expected, outcome.OutputBytes.ToArray());
        Assert.Equal([new UserScriptRange("work", start, start + count)], outcome.Mutation?.ChangedRanges);
        Assert.Empty(Assert.IsType<UserScriptMutationAudit>(outcome.Mutation).OutsideWriteRanges);
        Assert.Equal([new UserScriptRange("work", 2, 4)], request.Writable);
    }

    /// <summary>Writes just outside either boundary or crossing an edge refuse the complete staged result in every phase.</summary>
    [Theory]
    [InlineData(UserScriptPhase.Global, 1, 1, 1, 2)]
    [InlineData(UserScriptPhase.Global, 4, 1, 4, 5)]
    [InlineData(UserScriptPhase.Global, 1, 2, 1, 2)]
    [InlineData(UserScriptPhase.Global, 3, 2, 4, 5)]
    [InlineData(UserScriptPhase.Pre, 3, 2, 4, 5)]
    [InlineData(UserScriptPhase.Post, 3, 2, 4, 5)]
    public async Task OutsideBoundaryRefusesAllBytes(UserScriptPhase phase, int start, int count, long outsideStart, long outsideEnd)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] changed = new byte[8];
        changed.AsSpan(start, count).Fill(1);
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), changed, token));
        UserScriptRequest request = CreateRequest([new("work", 2, 4)], phase: phase);

        UserScriptOutcome outcome = await CreateHost(workspace, runner).RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.Equal([new UserScriptRange("work", start, start + count)], outcome.Mutation?.ChangedRanges);
        Assert.Equal([new UserScriptRange("work", outsideStart, outsideEnd)], outcome.Mutation?.OutsideWriteRanges);
        Assert.Equal(UserScriptProcessorAdapter.Hash(changed), outcome.Execution?.AfterSha256);
        Assert.Equal([new UserScriptRange("work", 2, 4)], request.Writable);
        Assert.Equal(new byte[8], request.WorkBytes.ToArray());
    }

    /// <summary>Global growth, shrinkage and empty output refuse even a removed tail inside the writable union.</summary>
    [Theory]
    [InlineData(5, 5, 8)]
    [InlineData(10, 8, 10)]
    [InlineData(0, 0, 8)]
    public async Task GlobalLengthChangeRefusesAllBytes(int finalLength, long changedStart, long changedEnd)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] changed = new byte[finalLength];
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), changed, token));
        UserScriptRequest request = CreateRequest(phase: UserScriptPhase.Global);

        UserScriptOutcome outcome = await CreateHost(workspace, runner).RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.Contains(outcome.Warnings, warning => warning.Code == UserScriptWarningCode.LengthChanged);
        Assert.Equal([new UserScriptRange("work", changedStart, changedEnd)], outcome.Mutation?.ChangedRanges);
        Assert.Equal(finalLength, outcome.Mutation?.ResultLength);
        Assert.Equal(UserScriptProcessorAdapter.Hash(changed), outcome.Execution?.AfterSha256);
        Assert.Equal([new UserScriptRange("work", 0, 8)], request.Writable);
    }

    /// <summary>Oversized optional result data invalidates an otherwise successful script.</summary>
    [Fact]
    public async Task OversizedResultIsUnusable()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) => WriteResultAsync(command.WorkingDirectory,
            "{\"notes\":[\"" + new string('x', UserScriptLimits.MaximumResultBytes) + "\"]}", token));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.UnreadableResult, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
    }

    /// <summary>Input mutations are reported and ignored while work.bin remains the only adopted output.</summary>
    [Fact]
    public async Task ChangedInputCopyIsIgnoredWithWarning()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "inputs", "dp.bin"), new ReadOnlyMemory<byte>([9]), token));
        UserScriptRequest request = CreateRequest();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(new byte[8], outcome.OutputBytes.ToArray());
        Assert.Equal(InputSource, Assert.Single(request.Inputs).Bytes.ToArray());
        Assert.Equal(["dp"], outcome.Mutation?.ChangedInputSlots);
        Assert.Equal(UserScriptWarningCode.InputCopyChanged, Assert.Single(outcome.Warnings).Code);
    }

    /// <summary>An unapproved content hash prompts for approval without executing anything.</summary>
    [Fact]
    public async Task NewHashRequiresApprovalBeforeExecution()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ApprovalStore approvals = new(false);
        UserScriptRequest previous = CreateRequest();
        await approvals.ApproveAsync(previous.Script.Sha256, TestContext.Current.CancellationToken);
        UserScriptRequest changed = CreateRequest(script: Encoding.UTF8.GetBytes("# changed\n"));
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner, approvals);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(changed, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.ApprovalRequired, outcome.Kind);
        Assert.Equal(changed.Script, outcome.Script);
        Assert.Empty(runner.Commands);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging")));
    }
}
