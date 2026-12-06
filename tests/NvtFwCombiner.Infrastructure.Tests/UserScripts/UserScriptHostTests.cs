// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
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
    [InlineData(UserScriptPhase.Global, 5, 5, 8)]
    [InlineData(UserScriptPhase.Global, 10, 8, 10)]
    [InlineData(UserScriptPhase.Global, 0, 0, 8)]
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
        UserScriptRequest previous = CreateRequest();
        UserScriptRequest changed = CreateRequest(script: Encoding.UTF8.GetBytes("# changed\n"), allowed: [previous.Script.Sha256]);
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(changed, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.ApprovalRequired, outcome.Kind);
        Assert.Equal(changed.Script, outcome.Script);
        Assert.Empty(runner.Commands);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging")));
    }

    /// <summary>Every range edge and the gap obey the same half-open allowance in all three phases.</summary>
    [Theory]
    [InlineData(UserScriptPhase.Pre, 1, false)]
    [InlineData(UserScriptPhase.Pre, 2, true)]
    [InlineData(UserScriptPhase.Pre, 3, true)]
    [InlineData(UserScriptPhase.Pre, 4, false)]
    [InlineData(UserScriptPhase.Pre, 5, false)]
    [InlineData(UserScriptPhase.Pre, 6, true)]
    [InlineData(UserScriptPhase.Pre, 7, true)]
    [InlineData(UserScriptPhase.Pre, 8, false)]
    [InlineData(UserScriptPhase.Pre, 9, false)]
    [InlineData(UserScriptPhase.Post, 1, false)]
    [InlineData(UserScriptPhase.Post, 2, true)]
    [InlineData(UserScriptPhase.Post, 3, true)]
    [InlineData(UserScriptPhase.Post, 4, false)]
    [InlineData(UserScriptPhase.Post, 5, false)]
    [InlineData(UserScriptPhase.Post, 6, true)]
    [InlineData(UserScriptPhase.Post, 7, true)]
    [InlineData(UserScriptPhase.Post, 8, false)]
    [InlineData(UserScriptPhase.Post, 9, false)]
    [InlineData(UserScriptPhase.Global, 1, false)]
    [InlineData(UserScriptPhase.Global, 2, true)]
    [InlineData(UserScriptPhase.Global, 3, true)]
    [InlineData(UserScriptPhase.Global, 4, false)]
    [InlineData(UserScriptPhase.Global, 5, false)]
    [InlineData(UserScriptPhase.Global, 6, true)]
    [InlineData(UserScriptPhase.Global, 7, true)]
    [InlineData(UserScriptPhase.Global, 8, false)]
    [InlineData(UserScriptPhase.Global, 9, false)]
    public async Task DeclaredRangeBoundariesControlDelivery(UserScriptPhase phase, int offset, bool allowed)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] changed = new byte[10];
        changed[offset] = 1;
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), changed, token));
        UserScriptRequest request = CreateRequest([new("work", 2, 4), new("work", 6, 8)], phase: phase, work: new byte[10]);

        UserScriptOutcome outcome = await CreateHost(workspace, runner).RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(allowed ? UserScriptOutcomeKind.Usable : UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(allowed ? null : UserScriptFailureReason.OutputMutationNotAllowed, outcome.FailureReason);
        Assert.Equal(allowed ? changed : [], outcome.OutputBytes.ToArray());
        Assert.Equal([new UserScriptRange("work", offset, offset + 1)], outcome.Mutation?.ChangedRanges);
        UserScriptRange[] outside = allowed ? [] : [new("work", offset, offset + 1)];
        Assert.Equal(outside, outcome.Mutation?.OutsideWriteRanges);
        Assert.Equal(10, outcome.Mutation?.ResultLength);
        Assert.Equal(new byte[10], request.WorkBytes.ToArray());
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }

    /// <summary>A zero replacing nonzero data is a real outside write; rewriting an unchanged byte is not.</summary>
    [Theory]
    [InlineData(UserScriptPhase.Pre, 0, UserScriptOutcomeKind.Unusable)]
    [InlineData(UserScriptPhase.Pre, 7, UserScriptOutcomeKind.Usable)]
    [InlineData(UserScriptPhase.Post, 0, UserScriptOutcomeKind.Unusable)]
    [InlineData(UserScriptPhase.Post, 7, UserScriptOutcomeKind.Usable)]
    [InlineData(UserScriptPhase.Global, 0, UserScriptOutcomeKind.Unusable)]
    [InlineData(UserScriptPhase.Global, 7, UserScriptOutcomeKind.Usable)]
    public async Task OutsideZeroAndUnchangedRewritesUseActualDifferences(UserScriptPhase phase, byte value, UserScriptOutcomeKind kind)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] original = [0, 7, 0, 0, 0, 0, 0, 0];
        byte[] changed = [0, value, 0, 0, 0, 0, 0, 0];
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), changed, token));
        UserScriptRequest request = CreateRequest([new("work", 2, 4)], phase: phase, work: original);

        UserScriptOutcome outcome = await CreateHost(workspace, runner).RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(kind, outcome.Kind);
        Assert.Equal(value == 7 ? changed : [], outcome.OutputBytes.ToArray());
        UserScriptRange[] differences = value == 7 ? [] : [new("work", 1, 2)];
        Assert.Equal(differences, outcome.Mutation?.ChangedRanges);
        Assert.Equal(outcome.Mutation?.ChangedRanges, outcome.Mutation?.OutsideWriteRanges);
        Assert.Equal(value == 7 ? null : UserScriptFailureReason.OutputMutationNotAllowed, outcome.FailureReason);
        Assert.Equal(original, request.WorkBytes.ToArray());
    }

    /// <summary>Resizing preserves delivery unless a changed byte in the common extent is outside the allowance.</summary>
    [Theory]
    [InlineData(UserScriptPhase.Pre, 5, 2, true)]
    [InlineData(UserScriptPhase.Pre, 5, 1, false)]
    [InlineData(UserScriptPhase.Pre, 5, 4, false)]
    [InlineData(UserScriptPhase.Pre, 10, 2, true)]
    [InlineData(UserScriptPhase.Pre, 10, 1, false)]
    [InlineData(UserScriptPhase.Pre, 10, 4, false)]
    [InlineData(UserScriptPhase.Post, 5, 2, true)]
    [InlineData(UserScriptPhase.Post, 5, 1, false)]
    [InlineData(UserScriptPhase.Post, 5, 4, false)]
    [InlineData(UserScriptPhase.Post, 10, 2, true)]
    [InlineData(UserScriptPhase.Post, 10, 1, false)]
    [InlineData(UserScriptPhase.Post, 10, 4, false)]
    [InlineData(UserScriptPhase.Global, 5, 2, true)]
    [InlineData(UserScriptPhase.Global, 5, 1, false)]
    [InlineData(UserScriptPhase.Global, 5, 4, false)]
    [InlineData(UserScriptPhase.Global, 10, 2, true)]
    [InlineData(UserScriptPhase.Global, 10, 1, false)]
    [InlineData(UserScriptPhase.Global, 10, 4, false)]
    public async Task LengthChangeWithExistingWriteUsesOnlyCommonExtent(UserScriptPhase phase, int finalLength, int offset, bool allowed)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        byte[] changed = new byte[finalLength];
        changed[offset] = 1;
        ScriptRunner runner = new(async (command, token) =>
        {
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), changed, token);
            await WriteResultAsync(command.WorkingDirectory, """{"notes":["audit retained"]}""", token);
        });
        UserScriptRequest request = CreateRequest([new("work", 2, 4)], phase: phase);

        UserScriptOutcome outcome = await CreateHost(workspace, runner).RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(allowed ? UserScriptOutcomeKind.Usable : UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(allowed ? null : UserScriptFailureReason.OutputMutationNotAllowed, outcome.FailureReason);
        Assert.Equal(allowed ? changed : [], outcome.OutputBytes.ToArray());
        Assert.Equal(finalLength, outcome.Mutation?.ResultLength);
        Assert.Equal(8, outcome.Mutation?.OriginalLength);
        Assert.Contains(outcome.Warnings, warning => warning.Code == UserScriptWarningCode.LengthChanged);
        Assert.Equal(["audit retained"], outcome.Notes);
        Assert.Equal(NvtFwCombiner.Domain.CanonicalSha256.Compute(changed), outcome.Execution?.AfterSha256);
        Assert.Equal(new byte[8], request.WorkBytes.ToArray());
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }
}
