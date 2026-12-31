using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Automatic loose output selection and report protection for AB Merge.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>The CLI chooses the automatic primary in the working directory and reserves it against the report.</summary>
    [Fact]
    public async Task LooseBuildWithoutOutputProtectsItsAutomaticPrimaryFromTheReportAsync()
    {
        using var workspace = TempWorkspace.Create("ab-cli-automatic-loose");
        string[] arguments =
        [
            "build", "--profile", "NT51929", "--loose-files",
            "--dp-ab", workspace.Write("dp.bin", new byte[0x80000]),
            "--tp-a", workspace.Write("a.bin", CreateTp(0x84, 0x17)),
            "--tp-b", workspace.Write("b.bin", CreateTp(0x85, 0x19)),
        ];
        CompositionHostServices host = BootstrapTestHost.Services;
        CliChoiceRecordingExecution execution = CaptureDeliveryExecution(host);
        CancellationToken token = TestContext.Current.CancellationToken;

        _ = await CliTestHarness.RunAbAsync(host, arguments, token, execution);

        AcceptedCompositionExecutionRequest request = Assert.Single(execution.Requests);
        RunDestination.Loose loose = Assert.IsType<RunDestination.Loose>(request.Destination);
        OutputTarget.Automatic primary = Assert.IsType<OutputTarget.Automatic>(loose.Primary);
        Assert.Equal(Environment.CurrentDirectory, primary.Directory);
        Assert.Null(loose.AdditionalDelivery);

        string fileName = host.CompositionOutputNaming.ResolveAcceptedOutput(request.AcceptedSession).OutputName.FileName;
        string reportPath = Path.Combine(primary.Directory, fileName);
        CliRunResult conflict = await CliTestHarness.RunAsync(
            ["ab-merge", .. arguments, "--report", reportPath], token);

        Assert.Equal(70, conflict.ExitCode);
        Assert.Contains("Report path must not overwrite built firmware output.", conflict.Error, StringComparison.Ordinal);
        Assert.Contains("--report", conflict.Error, StringComparison.Ordinal);
        Assert.Empty(conflict.Output);
        Assert.False(File.Exists(reportPath));
    }
}
