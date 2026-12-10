// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Sequence integration reuses the real staged host and existing fake process runner.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>The sequence retains refused host mutation facts and starts no later global.</summary>
    [Fact]
    public async Task SequenceRetainsRefusedHostMutationAuditAndStopsNextGlobal()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-sequence");
        List<byte[]> before = [];
        byte[] actual = [0, 0, 0, 0, 0, 0, 0, 0, 8, 9];
        ScriptRunner runner = new(async (command, token) =>
        {
            before.Add(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), token));
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), actual, token);
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "inputs", "dp.bin"), new ReadOnlyMemory<byte>([9]), token);
            await WriteResultAsync(command.WorkingDirectory, """{"notes":["retained"]}""", token);
        });
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptApprovalStore approvals = new(workspace.PathFor("user"), TimeProvider.System);
        string source = workspace.Write("source.py", ScriptSource);
        UserScriptLibraryResult imported = await library.ImportAsync("example.py", source, TestContext.Current.CancellationToken);
        UserScriptIdentity identity = Assert.IsType<UserScriptIdentity>(imported.Identity);
        await approvals.ApproveAsync(identity.Sha256, TestContext.Current.CancellationToken);
        UserScriptRequest template = CreateRequest();
        UserScriptSequenceStep global = new(identity, template.Language, template.Parameters);
        StagedExternalProcessorHost host = new(workspace.PathFor("staging"), runner,
            new UserScriptProcessorAdapter(approvals, new(), new(false, _ => workspace.PathFor("interpreter")), TimeProvider.System));
        UserScriptSequence sequence = new(host, library, approvals);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, template.WorkBytes, [], [], [global, global], [],
            (bytes, token) =>
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.FromResult(UserScriptMappingResult.Success(bytes));
            }, invocation => new UserScriptRequest("sequence-" + invocation.StepNumber, template.Ic, template.Rule,
                invocation.StepNumber, invocation.Phase, invocation.Step.Parameters, invocation.Step.Script,
                invocation.Step.Language, invocation.ScriptBytes, invocation.WorkBytes, template.Regions,
                template.Fields, template.Inputs, template.Writable, invocation.Step.TimeoutSeconds));

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ScriptFailed, result.Code);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, result.Audit[0].FailureReason);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Equal(new byte[8], Assert.Single(before));
        Assert.Equal(2, runner.Commands.Count); // One version probe and one refused script.
        Assert.Equal([UserScriptSequenceDisposition.Failed, UserScriptSequenceDisposition.NotStarted],
            result.Audit.Select(static step => step.Disposition));
        Assert.Equal([new UserScriptRange("work", 8, 10)], result.Audit[0].ChangedRanges);
        Assert.Equal([new UserScriptRange("work", 8, 10)], result.Audit[0].OutsideWriteRanges);
        Assert.Equal(2, result.Audit[0].LengthChange);
        Assert.Equal(["dp"], result.Audit[0].ChangedInputSlots);
        Assert.Equal(["retained"], result.Audit[0].Notes);
        Assert.Equal([UserScriptWarningCode.LengthChanged, UserScriptWarningCode.OutsideWriteRange,
            UserScriptWarningCode.InputCopyChanged], result.Audit[0].Warnings.Select(warning => warning.Code));
        Assert.Equal(UserScriptPhase.Global, result.Audit[0].Phase);
        Assert.Equal(UserScriptProcessorAdapter.Hash(actual), result.Audit[0].AfterSha256);
        Assert.Null(result.Audit[1].BeforeSha256);
        Assert.Equal(InputSource, Assert.Single(template.Inputs).Bytes.ToArray());
    }

    /// <summary>Built-in global scripts start neither version probes nor scripts, even without approval.</summary>
    [Theory]
    [InlineData("Standard")]
    [InlineData("AB")]
    [InlineData("Replace")]
    public async Task BuiltInSequenceNeverStartsProcess(string builtInName)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-sequence");
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner, new ApprovalStore(false));
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptApprovalStore approvals = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptRequest template = CreateRequest();
        UserScriptSequenceStep global = new(template.Script, template.Language, template.Parameters);
        UserScriptSequence sequence = new(host, library, approvals);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.BuiltIn, template.WorkBytes, [], [], [global], [],
            (bytes, token) =>
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.FromResult(UserScriptMappingResult.Success(bytes));
            }, _ => throw new InvalidOperationException($"{builtInName} cannot request a user-script invocation."));

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal(template.WorkBytes.ToArray(), result.OutputBytes.ToArray());
        Assert.Equal(UserScriptSequenceDisposition.NotApplicable, Assert.Single(result.Audit).Disposition);
        Assert.Empty(runner.Commands);
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
        Assert.False(Directory.Exists(workspace.PathFor("user")));
    }
}
