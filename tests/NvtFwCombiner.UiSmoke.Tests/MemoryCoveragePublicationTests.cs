using System.Text.Json;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Merge and Replace publish complete displays without per-segment notifications.</summary>
public sealed class MemoryCoveragePublicationTests
{
    /// <summary>Setting a CtrlRAM slot or switching language publishes at most two complete displays.</summary>
    [Fact]
    public async Task CtrlRamReplacePublicationReplacesCompleteDisplayPerLifecycleTransition()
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

        OutputLayoutPresentationViewModel output = viewModel.Replace.OutputLayout;
        List<OutputLayoutPublication> publications = [];
        output.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            publications.Add(output.Current);
        };

        await viewModel.WorkflowSession.SetSlotFileAsync(
            normalSlot.SlotId,
            workspace.Write($"{normalSlot.SlotId}.bin", new byte[checked((int)normalLength)]),
            TestContext.Current.CancellationToken);

        AssertBoundedPublications();
        Assert.True(output.Current.Panel!.Layout!.AfterSegments.Count > 2,
            "The fixture must keep enough segments that per-item Add fan-out would be detected.");

        publications.Clear();
        viewModel.SelectedLanguage = "Traditional Chinese";

        AssertBoundedPublications();

        void AssertBoundedPublications()
        {
            Assert.InRange(publications.Count, 1, 2);
            Assert.Same(publications[^1], output.Current);
            Assert.All(publications, AssertCompletePanel);
            Assert.NotEmpty(output.Current.Panel!.Layout!.SectionLocators);
        }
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
            viewModel.Merge.OutputLayout.Current.Layout!.AfterSegments.Count > 2,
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
        Assert.Equal(host.Shell.Text.GetPendingInputText(MemoryPendingPrerequisite.GeneralMergeSourceMapping).Detail,
            host.Model.Notice.Reason);
        AssertCompletePanel(host.Shell.Merge.OutputLayout.Current);
    }

    private static void AssertCompletePanel(OutputLayoutPublication publication)
    {
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(publication.Panel);
        if (panel.Layout is { } layout)
        {
            Assert.Equal(publication.Revision, layout.AuthoringRevision);
            Assert.Equal(panel.NodeRoots, panel.Nodes.Select(node => node.Node));
            Assert.NotEmpty(layout.AfterSegments);
        }
        else
        {
            Assert.Empty(panel.Nodes);
            Assert.Empty(panel.NodeRoots);
        }
        Assert.Equal(publication.RangeLabel, panel.RangeLabel);
        Assert.Equal(publication.StartAddress, panel.StartAddress);
        Assert.Equal(publication.EndAddress, panel.EndAddress);
    }
}
