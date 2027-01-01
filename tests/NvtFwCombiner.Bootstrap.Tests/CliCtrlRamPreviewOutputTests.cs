using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>The requested file name of a CtrlRAM preview.</summary>
public sealed class CliCtrlRamPreviewOutputTests
{
    /// <summary>CtrlRAM preview names the requested output, as build does, and writes nothing.</summary>
    [Fact]
    public async Task CtrlRamReplacePreviewUsesTheRequestedFileName()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        (_, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        string basePath = workspace.Write("base.bin", bytes[CompositionSlotIds.ReplaceBase][..0x40000]);
        string replacementPath = workspace.Write("nf.bin", bytes["replace-ctrlram-nf"]);
        // Stop at execution so no external processor is needed.
        var execution = new CliChoiceRecordingExecution(host.CompositionExecution,
            refusal: new CompositionRefusal([new CompositionIssue("test.execution-stopped", "Execution seam reached.")]));

        _ = await CliTestHarness.RunReplaceAsync(host,
            ["preview", "--profile", "NT51929", "--ic-num", "single", "--base", basePath,
                "--ctrlram", $"replace-ctrlram-nf={replacementPath}", "--output", workspace.PathFor("result.bin")],
            TestContext.Current.CancellationToken, execution);

        RunDestination.Preview preview = Assert.IsType<RunDestination.Preview>(Assert.Single(execution.Requests).Destination);
        Assert.Equal("result.bin", preview.NameOverride);
        Assert.False(File.Exists(workspace.PathFor("result.bin")));
    }
}
