// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI delivery consumes the same Application defaults as confirmation.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Normal defaults to a folder, loose requires an option, and Dummy keeps its single primary.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task BuildUsesApplicationDeliveryDefaultAsync(bool dummy, bool loose, bool expectedBundle)
    {
        using var workspace = TempWorkspace.Create("ab-cli-delivery");
        CompositionHostServices host = BootstrapTestHost.Services;
        CliChoiceRecordingExecution execution = CaptureDeliveryExecution(host);
        string[] mode = dummy ? ["--dp-mode", "dummy", "--acknowledge-non-tp-ff"]
            : ["--dp-ab", workspace.Write("dp.bin", new byte[0x80000])];
        string[] delivery = loose ? ["--loose-files"] : [];

        CliRunResult result = await CliTestHarness.RunAbAsync(host,
            ["build", "--profile", "NT51929", .. mode, .. delivery,
                "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 1)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2))],
            TestContext.Current.CancellationToken, execution);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("test.capture", result.Error, StringComparison.Ordinal);
        AcceptedCompositionExecutionRequest request = Assert.Single(execution.Requests);
        CompositionOutputBundleProposal proposal = host.CompositionOutputNaming.ResolveAcceptedBundleProposal(request.AcceptedSession);
        Assert.Equal(!dummy, proposal.DefaultBundleEnabled);
        Assert.Equal(expectedBundle, request.OutputBundle is not null);
        Assert.Equal(expectedBundle ? proposal.FolderName : null, request.OutputBundle?.FolderName);
        string date = Assert.Single(proposal.OutputPreparation.OutputName.OutputNaming!.Tokens, static token => token.TokenId == "date").Value;
        Assert.Equal(dummy ? null : $"NT51929_TPFW_A_T8001_B_T8102_{date}.bin", proposal.TpFirmwareFileName);
        Assert.Equal(expectedBundle ? proposal.TpFirmwareFileName : null,
            request.OutputBundle?.Admission.OutputPreparation.TpFirmwareFileName);
        Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
    }

    /// <summary>All three A-only ICs may include their declared artifact in the default folder without a parent option.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public async Task DefaultBundleAcceptsAFlashCodeAsync(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using var workspace = TempWorkspace.Create("ab-cli-default-additional");
        CompositionHostServices host = BootstrapTestHost.Services;
        CliChoiceRecordingExecution execution = CaptureDeliveryExecution(host);

        CliRunResult result = await CliTestHarness.RunAbAsync(host,
            ["build", "--profile", icId, "--include-a-flashcode",
                "--dp-ab", workspace.Write("dp.bin", new byte[0x80000]),
                "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 1)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2))],
            TestContext.Current.CancellationToken, execution);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("test.capture", result.Error, StringComparison.Ordinal);
        CompositionOutputBundleIntent bundle = Assert.IsType<CompositionOutputBundleIntent>(Assert.Single(execution.Requests).OutputBundle);
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, bundle.AdditionalDelivery!.DeliveryKind);
        Assert.Equal(Path.GetFileNameWithoutExtension(bundle.OutputFileName), bundle.FolderName);
    }

    /// <summary>Loose A FlashCode without an override passes both automatic paths to the accepted execution.</summary>
    [Fact]
    public async Task LooseAFlashCodeUsesBothPreparedNamesAsync()
    {
        using var workspace = TempWorkspace.Create("ab-cli-auto-additional");
        CompositionHostServices host = BootstrapTestHost.Services;
        CliChoiceRecordingExecution execution = CaptureDeliveryExecution(host);
        CliRunResult run = await CliTestHarness.RunAbAsync(host,
            ["build", "--profile", "51929", "--loose-files", "--include-a-flashcode",
                "--dp-ab", workspace.Write("dp.bin", new byte[0x80000]),
                "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 1)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2))],
            TestContext.Current.CancellationToken, execution);

        Assert.Equal(1, run.ExitCode);
        AcceptedCompositionExecutionRequest request = Assert.Single(execution.Requests);
        CompositionOutputPreparation prepared = host.CompositionOutputNaming.ResolveAcceptedOutput(request.AcceptedSession);
        Assert.Null(request.OutputBundle);
        Assert.Null(request.AutomaticOutputDirectory);
        Assert.True(request.OutputPathUsesAutomaticName);
        Assert.True(request.AdditionalDeliveryOutputPathUsesAutomaticName);
        Assert.Equal(Path.GetFullPath(prepared.OutputName.FileName), request.OutputPath);
        Assert.Equal(Path.GetFullPath(Assert.Single(prepared.AdditionalDeliveries).SuggestedFileName), request.AdditionalDeliveryOutputPath);
    }

    /// <summary>An old explicit loose path requires an explicit loose-files option for Normal AB.</summary>
    [Fact]
    public async Task NormalOutputPathRequiresLooseFilesOptionAsync()
    {
        using var workspace = TempWorkspace.Create("ab-cli-output-delivery");
        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "build", "--profile", "NT51929",
                "--dp-ab", workspace.Write("dp.bin", new byte[0x80000]),
                "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 1)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2)),
                "--output", workspace.PathFor("output.bin")], TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("--output requires --loose-files", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    private static CliChoiceRecordingExecution CaptureDeliveryExecution(CompositionHostServices host)
    {
        return new CliChoiceRecordingExecution(host.CompositionExecution,
            static () => throw new CompositionPreRunRefusalException([new CompositionIssue("test.capture", "Captured before writing.")]));
    }
}
