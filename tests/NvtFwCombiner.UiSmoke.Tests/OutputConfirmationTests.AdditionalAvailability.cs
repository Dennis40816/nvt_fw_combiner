using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>AB-only availability, disabled hover reasons, and additional-delivery selection reset.</summary>
public sealed partial class OutputConfirmationTests
{
    /// <summary>Every AB confirmation shows the A-only choice and a disabled choice opens its localized reason on hover.</summary>
    [AvaloniaTheory]
    [InlineData("NT51950", false, false, "OutputDeliveryAdditionalUnavailable")]
    [InlineData("NT51950", true, false, "OutputDeliveryAdditionalUnavailable")]
    [InlineData("NT51929", false, true, "")]
    [InlineData("NT51929", true, true, "")]
    public async Task AbAdditionalChoiceShowsAvailabilityAndHoverReason(string ic, bool chinese, bool supported, string reason)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-additional-availability");
        (CompositionHostServices host, CompiledAuthoringSessionPreparation prepared) = await PrepareConfirmationSessionAsync(
            workspace, ic, false, 1, 1, false, 0x97, 0xA6, false);
        CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(
            prepared.Snapshot!, TestContext.Current.CancellationToken)).Proposal!;
        OutputDeliveryConfirmationViewModel vm = new(host.CompositionOutputNaming,
            () => ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English));
        vm.Open(new OutputDeliveryRequest(proposal, false, proposal.OutputPreparation.AdditionalDeliveries.SingleOrDefault(),
            () => true, null, null, null, _ => Task.CompletedTask));
        OutputDeliveryConfirmationModal modal = new() { DataContext = vm, IsOpen = true };
        Window window = new() { Content = modal, Width = 980, Height = 820 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            CheckBox option = modal.FindControl<CheckBox>("AdditionalToggle")!;
            Assert.True(option.IsEffectivelyVisible);
            // Owner 12-18: the checkbox sits on its own row, not in the Delivery row with the Bundle toggle.
            ToggleSwitch bundle = modal.FindControl<ToggleSwitch>("BundleToggle")!;
            Assert.True(option.TranslatePoint(default, window)!.Value.Y >= bundle.TranslatePoint(new Point(0, bundle.Bounds.Height), window)!.Value.Y);
            Assert.Equal(supported, option.IsEnabled);
            Assert.False(option.IsChecked);
            Assert.Equal(supported ? null : vm.Text.Format(reason, ic), ToolTip.GetTip(option));
            if (!supported)
            {
                Assert.Equal(chinese
                    ? "請匯出主要輸出，不另存純 A code 檔案。"
                    : "Export the main output without a separate A code file.",
                    ((string)ToolTip.GetTip(option)!).Split('\n')[2]);
            }
            ToolTip.SetShowDelay(option, 0);
            window.MouseMove(new Point(1, 1));
            window.MouseMove(option.TranslatePoint(new Point(option.Bounds.Width / 2, option.Bounds.Height / 2), window)!.Value);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            // Avalonia does not report a disabled control as pointer-over; the opened tooltip is the evidence of the hover.
            Assert.Equal(supported, option.IsPointerOver);
            Assert.Equal(!supported, ToolTip.GetIsOpen(option));
        }
        finally { window.Close(); }
    }

    /// <summary>Customized Merge, and an IC that has no AB Merge at all, show no A-only choice, not even a disabled one.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonAbConfirmationHidesAdditionalChoice(bool icWithoutAbMerge)
    {
        using TempWorkspace workspace = TempWorkspace.Create("non-ab-additional-hidden");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        if (icWithoutAbMerge) { await host.LoadStandardAsync("NT51928", "nt51928-gen-flash"); }
        else { await host.LoadGeneralAsync(workspace); }
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        Assert.True(host.Shell.OutputDelivery.IsOpen);
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        Assert.False(modal.FindControl<CheckBox>("AdditionalToggle")!.IsEffectivelyVisible);
    }

    /// <summary>Changing a checked supported proposal to an unsupported selection clears both loose and bundle requests.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchingToUnsupportedSelectionClearsAdditionalDelivery(bool bundle)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-additional-switch");
        CompositionHostServices supportedHost = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal supported = await PrepareLegacyProposalAsync(supportedHost, workspace);
        (CompositionHostServices host, CompiledAuthoringSessionPreparation prepared) = await PrepareConfirmationSessionAsync(
            workspace, "NT51950", false, 1, 1, false, 0x97, 0xA6, false);
        CompositionOutputBundleProposal unsupported = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(
            prepared.Snapshot!, TestContext.Current.CancellationToken)).Proposal!;
        RunDestination? decision = null;
        OutputDeliveryConfirmationViewModel vm = new(host.CompositionOutputNaming,
            () => ShellTextResources.For(ShellLanguage.English));
        OutputDeliveryRequest request = new(supported, false, Assert.Single(supported.OutputPreparation.AdditionalDeliveries),
            () => true, null, null, null, result => { decision = result; return Task.CompletedTask; });
        vm.Open(request);
        vm.SetAdditionalDeliveryEnabled(true);
        Assert.True(vm.AdditionalDeliveryEnabled);
        vm.Open(request with { Proposal = unsupported, AdditionalDelivery = null }, preserveDeliveryState: true);
        vm.SetBundleEnabled(bundle);
        vm.SetParentDirectory(workspace.Root);
        vm.SetAdditionalDeliveryEnabled(true);
        Assert.False(vm.AdditionalDeliveryEnabled);
        Assert.False(vm.OffersAdditionalDelivery);
        if (bundle) { await vm.ConfirmBundleAsync(); }
        else { await vm.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"), usesAutomaticName: true)), prepareModeSpecific: false); }
        Assert.NotNull(decision);
        if (bundle) { Assert.Null(Assert.IsType<RunDestination.Bundle>(decision).Intent.AdditionalDelivery); }
        else { Assert.Null(Assert.IsType<RunDestination.Loose>(decision).AdditionalDelivery); }
    }
}
