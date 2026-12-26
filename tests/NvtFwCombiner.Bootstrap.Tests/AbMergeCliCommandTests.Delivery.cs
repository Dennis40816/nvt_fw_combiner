// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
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
        CompositionOutputBundleProposal proposal = host.CompositionOutputNaming.ResolveAcceptedBundleProposal(request.AcceptedSession).Proposal!;
        Assert.Equal(!dummy, proposal.DefaultBundleEnabled);
        CompositionOutputBundleIntent? bundle = (request.Destination as RunDestination.Bundle)?.Intent;
        Assert.Equal(expectedBundle, bundle is not null);
        Assert.Equal(expectedBundle ? proposal.FolderName : null, bundle?.FolderName);
        string date = Assert.Single(proposal.OutputPreparation.OutputName.OutputNaming!.Tokens, static token => token.TokenId == "date").Value;
        Assert.Equal(dummy ? null : $"NT51929_TPFW_A_T8001_B_T8102_{date}.bin", proposal.TpFirmwareFileName);
        Assert.Equal(expectedBundle ? proposal.TpFirmwareFileName : null,
            bundle?.Admission.OutputPreparation.TpFirmwareFileName);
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
        Assert.Equal($"error: test.capture: Captured before writing.{Environment.NewLine}", result.Error);
        CompositionOutputBundleIntent bundle = Assert.IsType<RunDestination.Bundle>(Assert.Single(execution.Requests).Destination).Intent;
        CompositionOutputPreparation prepared = bundle.Admission.OutputPreparation;
        CompositionAdditionalDeliveryPlan offer = Assert.Single(prepared.AdditionalDeliveries);
        string date = Assert.Single(prepared.OutputName.OutputNaming!.Tokens, static token => token.TokenId == "date").Value;
        Assert.Equal("ab-a-flashcode", offer.DeliveryKind);
        Assert.Equal(new ByteRange(0, 0x40000), offer.SourceRange);
        Assert.Equal($"{icId}_FlashCode_D0000T8001_{date}.bin", offer.SuggestedFileName);
        CompositionAdditionalDeliveryPlan selected = Assert.IsType<CompositionAdditionalDeliveryPlan>(bundle.AdditionalDelivery);
        Assert.Equal((offer.DeliveryKind, offer.SourceRange, offer.SuggestedFileName),
            (selected.DeliveryKind, selected.SourceRange, selected.FileName));
        Assert.Equal(Path.GetFileNameWithoutExtension(bundle.OutputFileName), bundle.FolderName);
    }

    /// <summary>One accepted TP supplies two confirmation rows and only one physical source copy.</summary>
    [Fact]
    public async Task SharedTpConfirmationRetainsBothRolesAndOneSourceAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-confirmation-shared-tp");
        string tp = workspace.Write("tp.bin", CreateTp(0x80, 1));
        CompositionHostServices host = BootstrapTestHost.Services;
        Dictionary<string, string> inputs = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = workspace.Write("dp.bin", new byte[0x80000]),
            [CompositionAddressSpaceIds.TpAInput] = tp,
            [CompositionAddressSpaceIds.TpBInput] = tp,
        };
        CancellationToken token = TestContext.Current.CancellationToken;
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(host, "NT51929", inputs, token);
        Assert.True(prepared.Succeeded);
        CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(prepared.Snapshot!, token)).Proposal!;
        CompositionOutputConfirmationSummary confirmation = Assert.IsType<CompositionOutputConfirmationSummary>(proposal.Confirmation);
        Assert.Equal(inputs.Keys, confirmation.Inputs.Select(static input => input.BindingId));
        Assert.Equal(["dp.bin", "tp.bin", "tp.bin"], confirmation.Inputs.Select(static input => input.SourceFileName));
        Assert.Equal(["dp.bin", "tp.bin"], proposal.Sources.Select(static source => source.OriginalFileName));
        Assert.Equal(proposal.Sources[1].Sha256, confirmation.Inputs[1].Sha256);
        Assert.Equal(proposal.Sources[1].Sha256, confirmation.Inputs[2].Sha256);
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
        _ = Assert.Single(prepared.AdditionalDeliveries);
        OutputTarget.Automatic beside = new(Path.GetFullPath("."));
        Assert.Equal(new RunDestination.Loose(beside, beside), request.Destination);
    }

    /// <summary>A failed loose A FlashCode write fails the command but keeps the committed primary output.</summary>
    [Fact]
    public async Task LooseAFlashCodeReadOnlyTargetFailsAndKeepsPrimaryAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to replace a read-only file.");
            return;
        }

        using var workspace = TempWorkspace.Create("ab-cli-loose-readonly");
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("zh-TW");
        string primaryPath = workspace.PathFor("ab.bin");
        string dpPath = workspace.Write("dp.bin", new byte[0x80000]);
        string tpAPath = workspace.Write("a.bin", CreateTp(0x80, 1));
        string tpBPath = workspace.Write("b.bin", CreateTp(0x81, 2));
        string aPath = workspace.Write(await PrepareAFlashCodeNameAsync(dpPath, tpAPath, tpBPath), []);
        FileAttributes attributes = File.GetAttributes(aPath);
        File.SetAttributes(aPath, attributes | FileAttributes.ReadOnly);
        try
        {
            CliRunResult result = await CliTestHarness.RunAsync(
                ["ab-merge", "build", "--profile", "NT51929", "--loose-files", "--include-a-flashcode",
                    "--dp-ab", dpPath, "--tp-a", tpAPath, "--tp-b", tpBPath, "--output", primaryPath],
                TestContext.Current.CancellationToken);

            Assert.Equal(1, result.ExitCode);
            Assert.StartsWith("Status: Build partially delivered" + Environment.NewLine, result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("Status: Succeeded", result.Output, StringComparison.Ordinal);
            Assert.Contains("delivery.ab-a-flashcode.failed", result.Error, StringComparison.Ordinal);
            Assert.True(File.Exists(primaryPath));
        }
        finally
        {
            File.SetAttributes(aPath, attributes);
        }
    }

    /// <summary>Either loose output aliasing an input must block both deliveries and preserve the firmware.</summary>
    [Theory]
    [InlineData(true, "A FlashCode output path must not overwrite AB input artifact")]
    [InlineData(false, "Output path must not overwrite input artifact 'tp-b-input'")]
    public async Task LooseBuildRejectsOutputPathThatAliasesInputAsync(bool aliasAFlashCode, string expectedError)
    {
        using var workspace = TempWorkspace.Create("ab-cli-loose-alias");
        byte[] dp = new byte[0x80000];
        byte[] tpA = CreateTp(0x80, 1);
        byte[] tpB = CreateTp(0x81, 2);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpAPath = workspace.Write("a.bin", tpA);
        string tpBPath = workspace.Write("b.bin", tpB);
        string aPath = workspace.PathFor(await PrepareAFlashCodeNameAsync(dpPath, tpAPath, tpBPath));
        string primaryPath = aliasAFlashCode ? workspace.PathFor("ab.bin") : tpBPath;
        if (aliasAFlashCode)
        {
            // The CLI always places A under its prepared name beside --output.
            File.Move(dpPath, aPath);
            dpPath = aPath;
        }

        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "build", "--profile", "NT51929", "--loose-files", "--include-a-flashcode",
                "--dp-ab", dpPath, "--tp-a", tpAPath, "--tp-b", tpBPath, "--output", primaryPath],
            TestContext.Current.CancellationToken);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
        Assert.Equal(dp, await File.ReadAllBytesAsync(dpPath, TestContext.Current.CancellationToken));
        Assert.Equal(tpA, await File.ReadAllBytesAsync(tpAPath, TestContext.Current.CancellationToken));
        Assert.Equal(tpB, await File.ReadAllBytesAsync(tpBPath, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(aliasAFlashCode ? primaryPath : aPath));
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

    /// <summary>Loose and bundle AB builds reject an undeclared A-only delivery with the shared Application reason.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnsupportedAFlashCodeUsesSharedReasonAsync(bool loose)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-cli-unavailable-additional");
        CompositionHostServices host = await CreateFormatCliHostAsync(workspace);
        CliChoiceRecordingExecution execution = CaptureDeliveryExecution(host);
        string[] inputs = CreateFormatCliArguments(workspace, "NT51950", 0x97);
        inputs[0] = "build";
        string[] delivery = loose ? ["--loose-files"] : ["--bundle-parent", workspace.Root];
        CliRunResult result = await CliTestHarness.RunAbAsync(host,
            [.. inputs[..^4], .. delivery, "--include-a-flashcode"], TestContext.Current.CancellationToken, execution);

        Assert.Equal(64, result.ExitCode);
        Assert.Equal($"error: bundle.additional-delivery-unavailable: NT51950 does not support exporting the A code by itself.{Environment.NewLine}", result.Error);
        Assert.Empty(execution.Requests);
        Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
    }

    private static async Task<string> PrepareAFlashCodeNameAsync(string dpPath, string tpAPath, string tpBPath)
    {
        var slots = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = dpPath,
            [CompositionAddressSpaceIds.TpAInput] = tpAPath,
            [CompositionAddressSpaceIds.TpBInput] = tpBPath,
        };
        CompositionOutputPreparation prepared = await AbMergeTestSupport.PrepareOutputAsync(
            BootstrapTestHost.Services, "NT51929", slots, TestContext.Current.CancellationToken);
        return Assert.Single(prepared.AdditionalDeliveries).SuggestedFileName;
    }

    private static CliChoiceRecordingExecution CaptureDeliveryExecution(CompositionHostServices host)
    {
        return new CliChoiceRecordingExecution(host.CompositionExecution,
            refusal: new CompositionRefusal([new CompositionIssue("test.capture", "Captured before writing.")]));
    }

    /// <summary>AB Build forwards optional intent through the same execution as the other commands.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BuildWithOptionalFooterMatchesSharedExecution(bool enabled)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        ICompositionExecution execution = CliFooterOptionTests.CreateExecution(host);
        CliChoiceRecordingExecution recording = new(execution);
        string[] footer = enabled ? ["--inx-footer", "checksum32"] : [];
        CliRunResult run = await CliTestHarness.RunAbAsync(host,
            ["build", "--profile", "NT51929", "--loose-files", "--output", workspace.PathFor("out.bin"),
                "--dp-ab", workspace.Write("dp.bin", new byte[0x80000]),
                "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 1)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2)), .. footer],
            TestContext.Current.CancellationToken, recording);

        Assert.True(run.ExitCode == 0, run.Error);
        AcceptedCompositionExecutionRequest request = Assert.Single(recording.Requests);
        Assert.Equal(enabled ? new VendorFooterIntent("inx", "inx-footer", "checksum32") : null, request.FooterIntent);
        CompositionRunResult expected = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(request.AcceptedSession, new RunDestination.Preview(), actionReadiness: request.ActionReadiness)
            {
                FooterIntent = request.FooterIntent,
            }, new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Report.Issues));
        Assert.Equal(expected.OutputBytes.ToArray(), File.ReadAllBytes(workspace.PathFor(enabled ? "out_INX.bin" : "out.bin")));
        Assert.Equal(enabled ? 0x80010 : 0x80000, expected.OutputSize);
    }
}
