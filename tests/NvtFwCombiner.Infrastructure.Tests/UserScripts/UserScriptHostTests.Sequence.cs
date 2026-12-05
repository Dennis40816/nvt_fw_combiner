// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Sequence integration reuses the real staged host and existing fake process runner.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Only tail-only growth reaches the next global; an outside write retains facts without reusable bytes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SequenceReusesHostMutationAuditAndHandsBytesToNextGlobal(bool outsideWrite)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-sequence");
        List<byte[]> before = [];
        byte[] actual = [0, Convert.ToByte(outsideWrite), 0, 0, 0, 0, 0, 0, 8, 9];
        ScriptRunner runner = new(async (command, token) =>
        {
            before.Add(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), token));
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), actual, token);
            await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "inputs", "dp.bin"), new ReadOnlyMemory<byte>([9]), token);
        });
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        string source = workspace.Write("source.py", ScriptSource);
        UserScriptLibraryResult imported = await library.ImportAsync("example.py", source, TestContext.Current.CancellationToken);
        UserScriptIdentity identity = Assert.IsType<UserScriptIdentity>(imported.Identity);
        UserScriptRequest template = CreateRequest([new("work", 0, 1)]);
        UserScriptSequenceStep global = new(identity, template.Language, template.Parameters);
        StagedExternalProcessorHost host = new(workspace.PathFor("staging"), runner,
            new UserScriptProcessorAdapter(new(), new(false, _ => workspace.PathFor("interpreter"),
                supportsStagedFileCustody: true), TimeProvider.System));
        UserScriptSequence sequence = new(host, library);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, template.WorkBytes, [], [], [global, global], [],
            (bytes, token) =>
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.FromResult(UserScriptMappingResult.Success(bytes));
            }, invocation => new UserScriptRequest("sequence-" + invocation.StepNumber, template.Ic, template.Rule,
                invocation.StepNumber, invocation.Phase, invocation.Step.Parameters, invocation.Step.Script,
                invocation.Step.Language, invocation.ScriptBytes, invocation.WorkBytes, template.Regions,
                template.Fields, template.Inputs, template.Writable, invocation.Step.TimeoutSeconds, allowedScriptHashes: invocation.AllowedScriptHashes),
            allowedScriptHashes: [identity.Sha256]);

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(outsideWrite ? UserScriptSequenceCode.ScriptFailed : UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal(outsideWrite ? [] : actual, result.OutputBytes.ToArray());
        Assert.Equal(new byte[8], before[0]);
        Assert.Equal(outsideWrite ? 1 : 2, before.Count);
        Assert.Equal(outsideWrite ? new byte[8] : actual, before[^1]);
        Assert.Equal(outsideWrite ? 2 : 4, runner.Commands.Count); // One version probe and one script per invocation.
        UserScriptRange[] ranges = outsideWrite ? [new("work", 1, 2), new("work", 8, 10)] : [new("work", 8, 10)];
        Assert.Equal(ranges, result.Audit[0].ChangedRanges);
        Assert.Equal(ranges, result.Audit[0].OutsideWriteRanges);
        Assert.Equal(2, result.Audit[0].LengthChange);
        Assert.Equal(["dp"], result.Audit[0].ChangedInputSlots);
        UserScriptWarningCode[] warningCodes = outsideWrite
            ? [UserScriptWarningCode.LengthChanged, UserScriptWarningCode.OutsideWriteRange,
                UserScriptWarningCode.OutsideWriteRange, UserScriptWarningCode.InputCopyChanged]
            : [UserScriptWarningCode.LengthChanged, UserScriptWarningCode.OutsideWriteRange, UserScriptWarningCode.InputCopyChanged];
        Assert.Equal(warningCodes, result.Audit[0].Warnings.Select(warning => warning.Code));
        Assert.Equal(UserScriptPhase.Global, result.Audit[0].Phase);
        Assert.Equal(outsideWrite ? null : result.Audit[0].AfterSha256, result.Audit[1].BeforeSha256);
        Assert.Equal(outsideWrite ? UserScriptFailureReason.OutputMutationNotAllowed : null, result.Audit[0].FailureReason);
        Assert.Equal(outsideWrite ? UserScriptSequenceDisposition.NotStarted : UserScriptSequenceDisposition.Ran, result.Audit[1].Disposition);
        Assert.Equal(10, result.Audit[0].ResultLength);
        Assert.Equal(NvtFwCombiner.Domain.CanonicalSha256.Compute(actual), result.Audit[0].AfterSha256);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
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
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptRequest template = CreateRequest();
        UserScriptSequenceStep global = new(template.Script, template.Language, template.Parameters);
        UserScriptSequence sequence = new(host, library);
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
