// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CustomizedMergeScriptRouteTests
{
    /// <summary>A real Python write outside the compiled mapping union prevents all publication.</summary>
    [Fact]
    public async Task AcceptedSessionRefusesOutsideWriteFromRealPython()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-script-outside");
        (CompositionHostServices host, ActiveSessionSnapshot session, string source) = await PrepareAsync(workspace);
        await ConfigurePythonAsync(host);
        string path = workspace.Write("outside.py", Encoding.UTF8.GetBytes(
            "from nfc_script import output, save\noutput('work')[1] = 0x55\nsave()\n"));
        UserScriptIdentity script = Assert.IsType<UserScriptIdentity>((await host.UserScriptCatalog.ImportAsync(
            "outside.py", path, TestContext.Current.CancellationToken)).Identity);
        long revision = await SelectGlobalAsync(host, script);
        string output = workspace.Write("output.bin", [0x77]);

        CompositionRunResult result = await RunAsync(host, session, output, revision, [script.Sha256]);

        Assert.False(result.Succeeded);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.False(result.Report.Output.Committed);
        UserScriptSequenceAudit audit = Assert.Single(result.Report.UserScripts!.Audit);
        Assert.Equal(UserScriptSequenceCode.ScriptFailed, result.Report.UserScripts.Code);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, audit.FailureReason);
        Assert.Equal([new UserScriptRange("work", 1, 2)], audit.OutsideWriteRanges);
        Assert.Equal(audit.OutsideWriteRanges, audit.ChangedRanges);
        Assert.StartsWith("Python ", audit.InterpreterVersion, StringComparison.Ordinal);
        Assert.Equal(0, audit.ExitCode);
        byte[] destination = await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken);
        byte[] original = await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([0x77], destination);
        Assert.Equal<byte>([0x10, 0x20, 0x30, 0x40], original);
    }
}
