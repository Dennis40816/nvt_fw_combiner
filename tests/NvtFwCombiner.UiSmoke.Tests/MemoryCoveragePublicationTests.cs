using System.Collections.Specialized;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>
/// Merge publishes the complete <see cref="OutputLayoutPublication"/> once.
/// Board decision 112: <see cref="ReplacePresentationViewModel.ReplaceCoverageSegments"/> and
/// <see cref="ReplacePresentationViewModel.CtrlRamOverview"/> publish with one collection Reset instead of a
/// Clear followed by one Add per segment.
/// </summary>
public sealed class MemoryCoveragePublicationTests
{
    /// <summary>Setting one CtrlRAM slot, and separately switching language, each publish
    /// <c>ReplaceCoverageSegments</c> and <c>CtrlRamOverview</c> with a small, bounded number of Resets
    /// (never a per-item Add) even though the pending/inspected lifecycle republishes more than once.</summary>
    [Fact]
    public async Task CtrlRamReplacePublicationReplacesCoverageWithOneReset()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("ctrlram-replace-coverage-publication");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51923";
        viewModel.WorkflowSession.SelectedNumber = "single";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-base",
            golden.ExpectedOutputPath(golden.CaseByIc("51923", "nt51923-gen-flash")),
            TestContext.Current.CancellationToken);

        FirmwareSlotViewModel normalSlot = Assert.Single(
            viewModel.Replace.ReplaceSlots,
            slot => slot.ReplaceInputRole == ReplaceInputRole.CtrlRam &&
                slot.CtrlRamDescriptionFacts?.TitleStem == "Normal CtrlRAM");
        long normalLength = Assert.Single(normalSlot.CtrlRamDescriptionFacts!.Sections).MaximumLength;

        List<NotifyCollectionChangedAction> coverageActions = [];
        List<NotifyCollectionChangedAction> overviewActions = [];
        viewModel.Replace.ReplaceCoverageSegments.CollectionChanged += (_, e) => coverageActions.Add(e.Action);
        viewModel.Replace.CtrlRamOverview.CollectionChanged += (_, e) => overviewActions.Add(e.Action);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            normalSlot.SlotId,
            workspace.Write($"{normalSlot.SlotId}.bin", new byte[checked((int)normalLength)]),
            TestContext.Current.CancellationToken);

        // Setting one slot republishes through the pending/inspected lifecycle (measured: 2 Resets for
        // ReplaceCoverageSegments); the bound stays far below the segment count so per-item Add fan-out
        // (one notification per segment) would still fail it.
        AssertOnlyResetsWithinBounds(coverageActions, maxNotifications: 2);
        AssertOnlyResetsWithinBounds(overviewActions, maxNotifications: 2);
        Assert.True(
            viewModel.Replace.ReplaceCoverageSegments.Count > 2,
            "The fixture must keep enough segments that per-item Add fan-out would be detected.");

        coverageActions.Clear();
        overviewActions.Clear();

        viewModel.SelectedLanguage = "Traditional Chinese";

        AssertOnlyResetsWithinBounds(coverageActions, maxNotifications: 2);
        AssertOnlyResetsWithinBounds(overviewActions, maxNotifications: 2);
    }

    /// <summary>Standard Merge with DP, TP and LDC inputs publishes complete displays with a
    /// small, bounded number of replacements, even though the pending/inspected
    /// lifecycle republishes more than once.</summary>
    [Fact]
    public async Task MergePublicationReplacesCompleteDisplayPerLifecycleTransition()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc("51928", "nt51928-gen-flash").GetProperty("inputs");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51928";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeDp,
            golden.ManifestPath(inputs.GetProperty("dp-input")),
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeTp,
            golden.ManifestPath(inputs.GetProperty("tp-input")),
            TestContext.Current.CancellationToken);

        List<OutputLayoutPublication> publications = [];
        viewModel.Merge.OutputLayout.PropertyChanged += (_, e) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), e.PropertyName);
            publications.Add(viewModel.Merge.OutputLayout.Current);
        };

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeLdc,
            golden.ManifestPath(inputs.GetProperty("ldc-input")),
            TestContext.Current.CancellationToken);

        // Pending/inspected lifecycle transitions may each publish, but segments never publish separately.
        Assert.InRange(publications.Count, 1, 3);
        Assert.Same(publications[^1], viewModel.Merge.OutputLayout.Current);
        AssertCompletePanel(publications[^1]);
        Assert.True(
            viewModel.Merge.OutputLayout.Current.CoverageSegments.Count > 2,
            "The fixture must keep enough segments that per-item Add fan-out would be detected.");

        publications.Clear();

        viewModel.SelectedLanguage = "Traditional Chinese";

        _ = Assert.Single(publications);
        Assert.Same(publications[0], viewModel.Merge.OutputLayout.Current);
        AssertCompletePanel(publications[0]);
    }

    /// <summary>The production Merge page follows atomic panel publications without retaining legacy map controls.</summary>
    [AvaloniaFact]
    public async Task MergePageFollowsAtomicPanelPublication()
    {
        using var workspace = TempWorkspace.Create("merge-panel-publication");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        OutputLayoutPanel panel = host.Panel;
        Assert.Same(host.Shell.Merge.OutputLayout.Current.Panel, panel.Model);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Same(panel, host.Panel);
        Assert.Same(host.Shell.Merge.OutputLayout.Current.Panel, panel.Model);
        Assert.Equal("等待來源對應", host.Model.Notice!.Title);
        Assert.Equal(Assert.Single(host.Shell.Merge.OutputLayout.Current.Rows).Detail, host.Model.Notice.Reason);
        AssertCompletePanel(host.Shell.Merge.OutputLayout.Current);
    }

    private static void AssertCompletePanel(OutputLayoutPublication publication)
    {
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(publication.Panel);
        Assert.Equal(publication.CoverageSegments, panel.Segments);
        Assert.Equal(publication.CoverageRows, panel.CoverageRows);
        Assert.Equal(publication.RangeLabel, panel.RangeLabel);
        Assert.Equal(publication.StartAddress, panel.StartAddress);
        Assert.Equal(publication.EndAddress, panel.EndAddress);
    }

    private static void AssertOnlyResetsWithinBounds(
        List<NotifyCollectionChangedAction> actions,
        int maxNotifications)
    {
        Assert.NotEmpty(actions);
        Assert.All(actions, action => Assert.Equal(NotifyCollectionChangedAction.Reset, action));
        Assert.True(
            actions.Count <= maxNotifications,
            $"Expected at most {maxNotifications} Reset notification(s), observed {actions.Count}.");
    }
}
