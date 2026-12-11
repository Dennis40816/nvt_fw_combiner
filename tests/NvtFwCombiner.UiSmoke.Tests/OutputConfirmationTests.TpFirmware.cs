// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Mandatory delivery names use the same accepted proposal in the modal and the writer.</summary>
public sealed partial class OutputConfirmationTests
{
    /// <summary>Both deliveries write the exact mandatory filename the modal holds; loose delivery shows it, the bundle lists TPFW.</summary>
    [AvaloniaTheory]
    [InlineData("NT51929", false, false)]
    [InlineData("NT51929", true, false)]
    [InlineData("NT51929", false, true)]
    [InlineData("NT51929", true, true)]
    [InlineData("NT51950", false, false)]
    [InlineData("NT51950", true, false)]
    [InlineData("NT51950", false, true)]
    [InlineData("NT51950", true, true)]
    [InlineData("NT51951", false, false)]
    [InlineData("NT51951", true, false)]
    [InlineData("NT51951", false, true)]
    [InlineData("NT51951", true, true)]
    public async Task TpFirmwareConfirmationMatchesWrittenFile(string icId, bool bundle, bool chineseDark)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-tpfw-written-name");
        (CompositionHostServices host, CompiledAuthoringSessionPreparation prepared) = await PrepareConfirmationSessionAsync(
            workspace, icId, false, 1, 1, false, 0x97, 0xA6, false);
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        ActiveSessionSnapshot session = prepared.Snapshot!;
        CompositionOutputBundleProposal proposal = await host.CompositionOutputNaming.PrepareBundleProposalAsync(
            session, TestContext.Current.CancellationToken);
        ShellTextResources text = ShellTextResources.For(chineseDark ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        OutputDeliveryConfirmationViewModel vm = new(host.CompositionOutputNaming, () => text);
        vm.Open(new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null, _ => Task.CompletedTask));
        vm.SetBundleEnabled(bundle);
        OutputDeliveryConfirmationModal modal = new() { DataContext = vm, IsOpen = true };
        Window window = new()
        {
            Width = 980,
            Height = 820,
            Content = modal,
            RequestedThemeVariant = chineseDark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        try
        {
            window.Show();
            Assert.Equal(!bundle, modal.FindControl<Grid>("TpFirmwareDeliveryRow")!.IsEffectivelyVisible);
            Assert.Equal(bundle, vm.DeliveryDescription.Contains("+ TPFW +", StringComparison.Ordinal));
            TextBlock shown = Assert.IsType<TextBlock>(modal.FindControl<TextBlock>("TpFirmwareFileNameValue"));
            Assert.Equal(proposal.TpFirmwareFileName, shown.Text);
            Assert.Equal(chineseDark ? "TP 韌體（TPFW）" : "TP firmware (TPFW)", text.OutputConfirmationTpFirmwareLabel);
            string directory = workspace.PathFor("delivery");
            _ = Directory.CreateDirectory(directory);
            Dictionary<string, string> paths = session.InputSlotStatuses.ToDictionary(
                static status => status.AddressSpaceId, static status => status.SelectedPathHint!, StringComparer.Ordinal);
            CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, paths, build: true,
                    automaticOutputDirectory: bundle ? null : directory,
                    actionReadiness: await host.AbMergeAuthoring.GetActionReadinessAsync(session, TestContext.Current.CancellationToken),
                    outputBundle: bundle ? proposal.CreateIntent(directory, proposal.FolderName) : null),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
            Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
            string deliveredDirectory = result.Report.BundleDelivery?.ResolvedDirectory ?? directory;
            Assert.Equal(shown.Text, Path.GetFileName(Assert.Single(Directory.EnumerateFiles(deliveredDirectory, "*_TPFW_*.bin"))));
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task<(CompositionHostServices Host, CompiledAuthoringSessionPreparation Prepared)> PrepareConfirmationSessionAsync(
        TempWorkspace workspace, string ic, bool dummy, byte countA, byte countB, bool oversizedTp,
        byte rawA, byte rawB, bool customAlias)
    {
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        Assert.True((await configuration.SaveAsync(customAlias ? [new("desay", "My_vendor", [rawA, rawB])] :
            configuration.CreateDefaultsDraft(), TestContext.Current.CancellationToken)).Succeeded);
        byte[] tp = new byte[dummy || ic == "NT51929" ? 0x40000 : oversizedTp ? 0x37010 : 0x37000];
        tp[0x22200] = 0x31;
        tp[0x22201] = 0xCE;
        tp[0x2220C] = rawA;
        tp[0x36000] = 0x42;
        tp[0x36001] = 0xBD;
        tp[0x36017] = countA;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x36FFC);
        byte[] tpB = (byte[])tp.Clone();
        tpB[0x36017] = countB;
        tpB[0x2220C] = rawB;
        List<CompiledAuthoringSelectedInput> inputs =
        [
            new("tp-a-input", workspace.Write("input-tpa.bin", tp), tp),
            new("tp-b-input", workspace.Write("input-tpb.bin", tpB), tpB),
        ];
        if (!dummy)
        {
            byte[] dp = new byte[ic == "NT51951" || countA > 1 ? 0x100000 : 0x80000];
            inputs.Insert(0, new CompiledAuthoringSelectedInput("dp-ab-input", workspace.Write("input-dp-ab.bin", dp), dp));
        }
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), ic, ic == "NT51950" ? countA == 1 ? "single" : "cascade" : null,
            inputs, dummy ? AbMergeDpMode.Dummy : AbMergeDpMode.Normal, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Code)));
        return (host, prepared);
    }
}
