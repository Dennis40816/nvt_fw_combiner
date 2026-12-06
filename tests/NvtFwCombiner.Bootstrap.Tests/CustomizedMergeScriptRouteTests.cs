// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Accepted Customized Merge sessions reach the production staged host and installed Python.</summary>
public sealed partial class CustomizedMergeScriptRouteTests
{
    /// <summary>Real Python reads accepted originals and the built work keyword; each new run requires consent.</summary>
    [Fact]
    public async Task AcceptedSessionRunsExampleWithRealPythonAndRequiresConsentAgain()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-script-route");
        (CompositionHostServices host, ActiveSessionSnapshot session, string source) = await PrepareAsync(workspace);
        await ConfigurePythonAsync(host);
        UserScriptIdentity script = await ImportExampleAsync(host);
        long revision = await SelectGlobalAsync(host, script);
        string output = workspace.PathFor("output.bin");

        CompositionRunResult prompt = await RunAsync(host, session, output);
        CompositionUserScriptRunSummary required = Assert.IsType<CompositionUserScriptRunSummary>(prompt.Report.UserScripts);
        Assert.False(prompt.Succeeded);
        Assert.Equal(revision, required.SettingsRevision);
        Assert.Equal(script.Name, Assert.Single(required.Confirmation!.Confirmations).Subject);
        Assert.Equal(script.Sha256, required.Confirmation.Confirmations[0].Sha256);
        Assert.Null(required.Sequence);
        Assert.False(File.Exists(output));

        CompositionRunResult result = await RunAsync(host, session, output, required.SettingsRevision, [script.Sha256]);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        byte[] expected = [0, 0, 0x20, 0x60, 0, 0];
        byte[] original = await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(expected, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal<byte>([0x10, 0x20, 0x30, 0x40], original);
        Assert.Equal(CanonicalSha256.Compute(expected), result.OutputSha256);
        Assert.Equal(6, result.Report.Output.Size);
        Assert.True(result.Report.Output.Committed);
        UserScriptSequenceAudit audit = Assert.Single(result.Report.UserScripts!.Audit);
        Assert.Equal(UserScriptPhase.Global, audit.Phase);
        Assert.Equal(UserScriptSequenceDisposition.Ran, audit.Disposition);
        Assert.StartsWith("Python ", audit.InterpreterVersion, StringComparison.Ordinal);
        Assert.Equal(0, audit.ExitCode);
        Assert.Equal([new UserScriptRange("work", 2, 4)], audit.ChangedRanges);
        Assert.Empty(audit.OutsideWriteRanges);
        Assert.Empty(audit.Warnings);
        Assert.Equal(result.OutputSha256, audit.AfterSha256);

        CompositionRunResult next = await RunAsync(host, session, workspace.PathFor("next.bin"));
        Assert.False(next.Succeeded);
        Assert.NotNull(next.Report.UserScripts!.Confirmation);
        Assert.False(File.Exists(workspace.PathFor("next.bin")));
    }

    /// <summary>A stale accepted consent revision refuses before mapping or publication.</summary>
    [Fact]
    public async Task AcceptedSessionRejectsStaleRevision()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-script-stale");
        (CompositionHostServices host, ActiveSessionSnapshot session, string _) = await PrepareAsync(workspace);
        await ConfigurePythonAsync(host);
        UserScriptIdentity script = await ImportExampleAsync(host);
        long revision = await SelectGlobalAsync(host, script);
        await ConfigurePythonAsync(host);

        CompositionRunResult result = await RunAsync(host, session, workspace.PathFor("output.bin"), revision, [script.Sha256]);

        Assert.False(result.Succeeded);
        Assert.Equal(UserScriptStoreFailure.StaleRevision, result.Report.UserScripts!.StoreFailure);
        Assert.Null(result.Report.UserScripts.Sequence);
        Assert.All(result.Report.Operations, static operation => Assert.Equal(OperationRunStatus.Skipped, operation.Status));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>Saving a valid interpreter path repairs a missing interpreter on the same host, with renewed consent.</summary>
    [Fact]
    public async Task AcceptedSessionRecoversAfterInterpreterSettingsAreRepaired()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-script-recovery");
        (CompositionHostServices host, ActiveSessionSnapshot session, string _) = await PrepareAsync(workspace);
        await ConfigurePythonAsync(host);
        UserScriptIdentity script = await ImportExampleAsync(host);
        _ = await SelectGlobalAsync(host, script);
        await ConfigurePythonAsync(host, workspace.PathFor("missing-python"));

        CompositionRunResult missing = await RunAsync(host, session, workspace.PathFor("missing.bin"));
        Assert.False(missing.Succeeded);
        Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, missing.Report.UserScripts!.StoreFailure);
        Assert.False(File.Exists(workspace.PathFor("missing.bin")));

        await ConfigurePythonAsync(host);
        CompositionRunResult prompt = await RunAsync(host, session, workspace.PathFor("recovered.bin"));
        Assert.NotNull(prompt.Report.UserScripts!.Confirmation);
        CompositionRunResult recovered = await RunAsync(host, session, workspace.PathFor("recovered.bin"),
            prompt.Report.UserScripts.SettingsRevision, [script.Sha256]);

        Assert.True(recovered.Succeeded, CompositionRunReportJson.Serialize(recovered));
        Assert.Equal<byte>([0, 0, 0x20, 0x60, 0, 0], recovered.OutputBytes.ToArray());
        Assert.StartsWith("Python ", Assert.Single(recovered.Report.UserScripts!.Audit).InterpreterVersion,
            StringComparison.Ordinal);
    }

    /// <summary>An empty global catalog preserves the original bytes, operations and absence of script reporting.</summary>
    [Fact]
    public async Task AcceptedSessionWithoutGlobalsPreservesTheExistingRun()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-script-empty");
        (CompositionHostServices host, ActiveSessionSnapshot session, string _) = await PrepareAsync(workspace);
        string output = workspace.PathFor("output.bin");

        CompositionRunResult result = await RunAsync(host, session, output);
        CompositionRunResult control = await CompositionExecutionTestSupport.Create(new CanonicalTestContext(host)).ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new Dictionary<string, string>(StringComparer.Ordinal),
                build: false, previewOutputFileName: "output.bin"), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.True(control.Succeeded);
        Assert.Equal(control.OutputBytes.ToArray(), result.OutputBytes.ToArray());
        Assert.Equivalent(control.Report.Mutations, result.Report.Mutations, strict: true);
        Assert.Equivalent(control.Report.Issues, result.Report.Issues, strict: true);
        Assert.Equivalent(control.Report.Operations, result.Report.Operations, strict: true);
        Assert.Null(result.Report.UserScripts);
        Assert.Equal(result.OutputBytes.ToArray(), await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }
}
