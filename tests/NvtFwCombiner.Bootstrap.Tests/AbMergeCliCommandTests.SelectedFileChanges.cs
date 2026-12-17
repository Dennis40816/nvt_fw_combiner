using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI selected-file admission regressions.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>A changed CLI selection produces the typed refusal and no output, report, or destination folder.</summary>
    [Fact]
    public async Task BuildPrintsSelectedFileRefusalAndExitsNonzero()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-cli-selected-file-change");
        CompositionHostServices host = await CreateFormatCliHostAsync(workspace);
        string[] args = CreateFormatCliArguments(workspace, "NT51950", 0x97);
        args[0] = "build";
        args[^3] = workspace.PathFor("not-created/output.bin");
        args[^1] = workspace.PathFor("not-created/report.json");
        args = [.. args, "--loose-files"];
        BeforeCliExecution changingExecution = new(host.CompositionExecution, () =>
        {
            byte[] bytes;
            using (FileStream stream = File.OpenRead(workspace.PathFor("a.bin")))
            {
                bytes = new byte[checked((int)stream.Length)];
                stream.ReadExactly(bytes);
            }
            bytes[0] ^= 0xFF;
            _ = workspace.Write("a.bin", bytes);
            return Task.CompletedTask;
        });
        CliCompositionServices services = new(host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, changingExecution, host.ReadVendorOptions);
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = await AbMergeCliCommandHandler.RunAsync(services, host.LocalFiles, args,
            output, error, TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Equal(1, changingExecution.Calls);
        Assert.Contains("input.artifact.content-snapshot-mismatch", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("tp-a-input", error.ToString(), StringComparison.Ordinal);
        Assert.Empty(output.ToString());
        Assert.False(File.Exists(workspace.PathFor("not-created/output.bin")));
        Assert.False(File.Exists(workspace.PathFor("not-created/report.json")));
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }
}
