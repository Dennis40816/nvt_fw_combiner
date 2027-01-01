using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Fixed-workflow CLI IC hints remain advisory and leave explicit profiles authoritative.</summary>
public sealed class CliIcMismatchWarningTests
{
    /// <summary>A mismatched DP filename warns on stderr while Standard Build keeps its profile and complete output.</summary>
    [Fact]
    public async Task StandardMergeFilenameIcMismatchWarnsWithoutChangingOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        dp[0x3E000] = 0x11;
        byte[] tp = new byte[0x3C000];
        StandardMergeTestSupport.StampValidSingleIcFirmwareConfig(tp);
        string outputPath = workspace.PathFor("out.bin");
        string reportPath = workspace.PathFor("report.json");

        CliRunResult run = await CliTestHarness.RunAsync(
            ["standard-merge", "build", "--profile", "NT51923",
                "--dp", workspace.Write("NT51927_dp.bin", dp), "--tp", workspace.Write("tp.bin", tp),
                "--output", outputPath, "--report", reportPath],
            TestContext.Current.CancellationToken);

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Contains(
            "File name suggests NT51927." + Environment.NewLine +
            "NT51927_dp.bin was selected for NT51923." + Environment.NewLine +
            "Check the input and --profile before using the output.", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("suggests NT51927", run.Output, StringComparison.Ordinal);
        byte[] expected = new byte[0x40000];
        expected.AsSpan().Fill(0xFF);
        tp.CopyTo(expected, 0);
        dp.AsSpan(0x3E000, 0x2000).CopyTo(expected.AsSpan(0x3E000));
        Assert.Equal(expected, await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken));
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken));
        Assert.StartsWith("nt51923-", report.RootElement.GetProperty("ProfileId").GetString(), StringComparison.Ordinal);
    }

    /// <summary>A mismatched replacement filename warns before execution without selecting another CtrlRAM profile.</summary>
    [Fact]
    public async Task CtrlRamReplaceFilenameIcMismatchWarnsWithoutChangingProfile()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        (_, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        string basePath = workspace.Write("base.bin", bytes[CompositionSlotIds.ReplaceBase][..0x40000]);
        string replacementPath = workspace.Write("NT51927_nf.bin", bytes["replace-ctrlram-nf"]);
        // Stop at execution so this advisory regression needs no external processor.
        var execution = new CliChoiceRecordingExecution(host.CompositionExecution,
            refusal: new CompositionRefusal([new CompositionIssue("test.execution-stopped", "Execution seam reached.")]));

        CliRunResult run = await CliTestHarness.RunReplaceAsync(host,
            ["preview", "--profile", "NT51929", "--ic-num", "single", "--base", basePath,
                "--ctrlram", $"replace-ctrlram-nf={replacementPath}"],
            TestContext.Current.CancellationToken, execution);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains(
            "File name suggests NT51927." + Environment.NewLine +
            "NT51927_nf.bin was selected for NT51929." + Environment.NewLine +
            "Check the input and --profile before using the output.", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("suggests NT51927", run.Output, StringComparison.Ordinal);
        Assert.Contains("test.execution-stopped", run.Error, StringComparison.Ordinal);
        AcceptedCompositionExecutionRequest request = Assert.Single(execution.Requests);
        Assert.StartsWith("nt51929-ctrlram-replace", request.AcceptedSession.ExactCapability!
            .CompiledComposition.V2Details.ProfileId, StringComparison.Ordinal);
    }
}
