using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>All primary ranges remain inspectable without persistent supporting cards.</summary>
public sealed class MemoryCoverageLegendTests
{
    /// <summary>The AB panel coalesces both banks while retaining every original operation and processing fact.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nt51950AbRowsCoalesceBanksAndPostbuildImports(bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("ab-content-legend");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: darkChinese, chinese: darkChinese);
        await host.LoadAbAsync("NT51950", "nt51950-ab-boe-d82t80");
        MemoryCoverageSegmentViewModel[] raw = [.. host.Model.Segments];
        Assert.Equal(["DP AB", "TP A", "TP B"], host.Model.Rows.Select(static row => row.Title));
        Assert.Equal(3, host.Panel.FindControl<Canvas>("LayoutBar")!.Children.Count);
        Assert.Equal(3, OutputLayoutPanelTestHost.LinesOf(host.Panel).Length);
        Assert.Equal(host.Model.Rows[1].Members[0].ContentArtifactIdentity, host.Model.Rows[2].Members[0].ContentArtifactIdentity);
        Assert.NotSame(host.LineFor(host.Model.Rows[1].Members[0]), host.LineFor(host.Model.Rows[2].Members[0]));
        Assert.Equal(raw, host.Model.Rows.SelectMany(static row => row.Members).OrderBy(static part => part.RangeStart));
        host.Open(host.Model.Rows[0].Members[0]);
        Assert.Equal(host.Model.Rows[0].Bands, host.Inline.Child!.GetVisualChildren()
            .OfType<CtrlRamZoomBar>().Select(static bar => bar.Lane));
        IReadOnlyList<OutputLayoutArea> areas = host.Model.DisplayAreas;
        Assert.Equal(host.Model.InputAreas!.Values, areas.Select(static area => area.Input));
        Assert.Equal([("dp-ab-input", 0L, 0x26000L), ("tp-a-input", 0x26000L, 0x2D000L), ("tp-b-input", 0x53000L, 0x2D000L)],
            areas.Select(static area => (area.Input.SourceSlotId, area.DisplayOffset, area.Length)));
        Assert.Equal([(0L, 0xA000L, 0L), (0x37000L, 0x4A000L, 0xA000L), (0x77000L, 0x80000L, 0x1D000L)],
            areas[0].Ranges.Select(static part => (part.Output.Range.Start, part.Output.Range.EndExclusive, part.DisplayOffset)));
        Assert.Equal(raw, areas.SelectMany(static area => area.Ranges).OrderBy(static part => part.Output.Range.Start)
            .SelectMany(static part => part.Members));
        Assert.All(areas, area => Assert.Equal(area.Input.OutputRanges, area.Ranges.Select(static part => part.Output)));
        Assert.Empty(host.Shell.Reports.ReportHistoryEntries);
    }

    /// <summary>One physical issue can cross file boundaries and move to separate positions on the rail.</summary>
    [AvaloniaFact]
    public async Task ByFileIssuesUseEachPhysicalIntersectionAfterResize()
    {
        using var workspace = TempWorkspace.Create("ab-issue-ranges");
        await using MergeOutputLayoutTestHost merge = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await merge.LoadAbAsync("NT51950", "nt51950-ab-boe-d82t80");
        using OutputLayoutPanelTestHost host = new(merge.Model);
        string space = merge.Model.Segments[0].AddressSpaceId!;
        host.Panel.SelectedIssueRanges = [new(space, 0x76000, 0x77001), new("source", 0, 1)];
        foreach (int width in new[] { 960, 1280 })
        {
            host.Window.Width = width;
            host.Layout();
            Canvas highlights = host.Panel.FindControl<Canvas>("LayoutIssueHighlights")!;
            Control[] markers = [.. highlights.Children.OrderBy(Canvas.GetLeft)];
            Assert.Equal(2, markers.Length);
            Assert.Equal(highlights.Bounds.Width * 0x1D000 / 0x80000, Canvas.GetLeft(markers[0]), 5);
            Assert.Equal(3, markers[0].Width);
            Assert.Equal(highlights.Bounds.Width * 0x7F000 / 0x80000, Canvas.GetLeft(markers[1]), 5);
        }
        host.Panel.SelectedIssueRanges = [];
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutIssueHighlights")!.Children);
    }

    /// <summary>One TP display share retains both contributors to the Standard overlay.</summary>
    [AvaloniaFact]
    public async Task StandardSharedWindowCountsOnceAndKeepsBothSources()
    {
        using var workspace = TempWorkspace.Create("standard-shared-window");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync("NT51950", "51950-dp-256k");
        OutputLayoutPanelModel model = host.Model;
        MemoryLayoutSnapshot layout = host.Shell.Merge.OutputLayout.Current.Layout!;
        Assert.Same(layout.InputAreas, model.InputAreas);
        Assert.Equal([("dp-input", 0L, 0x13000L), ("tp-input", 0x13000L, 0x2D000L)],
            model.DisplayAreas.Select(static area => (area.Input.SourceSlotId, area.DisplayOffset, area.Length)));
        MemoryLayoutSegment shared = Assert.Single(layout.AfterSegments, static segment => segment.Range.Contains(0xA000));
        Assert.Null(shared.ContentSource);
        Assert.Equal(["dp-input", "tp-input"], shared.ContributingOperations
            .SelectMany(static step => step.ExclusiveMergeSlots).Select(static slot => slot.SourceSpaceId));
        (Domain.Firmware.FirmwareAddressedRange? Output, long DisplayOffset, IReadOnlyList<MemoryCoverageSegmentViewModel>? Members) = Assert.Single(model.DisplayAreas[1].Ranges);
        MemoryCoverageSegmentViewModel member = Assert.Single(Members, segment => segment.RangeStart == shared.Range.Start);
        Assert.Same(Assert.Single(model.Segments, segment => segment.RangeStart == shared.Range.Start), member);
        Assert.Equal("DP BIN + TP BIN", member.SourceLabel);
        Assert.Equal(layout.Capacity, model.DisplayAreas.Sum(static area => area.Length));
    }

    /// <summary>Actual CtrlRAM keeps section context, partial focus and exact raw content ownership under the shared legend.</summary>
    [AvaloniaFact]
    public async Task Nt51950CtrlRamRetainsSectionOverviewAndDistinctReplacementBins()
    {
        using var workspace = TempWorkspace.Create("ctrlram-content-legend");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default)
        { Width = 1440, Height = 1032 };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
            await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(shell, TestContext.Current.CancellationToken);
            Render();
            IReadOnlyList<MemoryCoverageSegmentViewModel> raw = [.. shell.Replace.ReplaceCoverageSegments];
            IReadOnlyList<MemoryCoverageSegmentViewModel> runs = MemoryCoverageBarProjection.CoalesceContent(raw, shell.Text);
            Assert.Equal(raw, runs.SelectMany(run => run.DisplayParts.Count > 0 ? run.DisplayParts : [run]));
            Assert.Contains(raw, part => part.IsSelectedForWrite && part.ContentArtifactIdentity is not null);
            Assert.Contains(raw, part => part.UsesKeptPattern && part.ContentArtifactIdentity is not null);
            foreach (MemoryCoverageSegmentViewModel run in runs.Where(run => run.DisplayParts.Count > 0))
            {
                _ = Assert.Single(run.DisplayParts.Select(part => part.ContentArtifactIdentity).Distinct());
            }
            Assert.Contains(shell.Replace.CtrlRamFocusLanes.SelectMany(lane => lane.Ranges), row =>
                row.DisplayParts.Any(part => part.IsSelectedForWrite) && row.DisplayParts.Any(part => part.UsesKeptPattern));
            OutputLayoutPanel panel = Assert.Single(window.GetVisualDescendants().OfType<OutputLayoutPanel>(),
                static control => control.IsEffectivelyVisible);
            OutputLayoutPanelModel model = Assert.IsType<OutputLayoutPanelModel>(shell.Replace.OutputLayout.Current.Panel);
            Assert.Same(model, panel.Model);
            Assert.Equal(MemoryLayoutFactStatus.Unavailable, model.InputAreas!.Status);
            Assert.Equal(MemoryLayoutFactUnavailableReason.NotDeclared, model.InputAreas.UnavailableReason);
            Assert.Empty(model.DisplayAreas);
            Assert.All(model.Segments, static section => Assert.Null(section.ContentArtifactIdentity));
            Assert.Contains(model.Rows.SelectMany(static row => row.Members),
                static segment => segment.IsSelectedForWrite && segment.CtrlRamRegionRole == CtrlRamRegionRole.Nf);
            Assert.Contains(model.Rows.SelectMany(static row => row.Members),
                static segment => segment.CtrlRamRegionRole == CtrlRamRegionRole.Nf &&
                    (segment.UsesKeptPattern || segment.DisplayParts.Any(static part => part.UsesKeptPattern)));
            SaveFrame(window, "nt51950-ctrlram-content.png");
        }
        finally { await CloseAndFlushAsync(window); }
    }

    private static void SaveFrame(Window window, string name)
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrEmpty(directory)) { return; }
        _ = Directory.CreateDirectory(directory);
        using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        frame.SavePng(Path.Combine(directory, name));
    }

    /// <summary>Real NT51928 inputs keep exact DP/TP/LDC facts across workflows and relocalization.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task StandardLegendKeepsEveryRangeWithoutDefaultCards(bool darkChinese, bool replace)
    {
        if (!replace)
        {
            using var mergeWorkspace = TempWorkspace.Create("merge-file-areas");
            await using MergeOutputLayoutTestHost mergeHost = await MergeOutputLayoutTestHost.CreateAsync(mergeWorkspace, dark: darkChinese, chinese: darkChinese);
            await mergeHost.LoadStandardAsync("NT51928", "nt51928-gen-flash");
            OutputLayoutPanelModel originalModel = mergeHost.Model;
            Assert.Equal(originalModel.Segments.Where(static segment => segment.IsPrimaryContent).OrderBy(static segment => segment.RangeStart),
                originalModel.Rows.SelectMany(static row => row.Members)
                    // brief-ui-mlab.md, Look 11: unmapped regions are hatched, not clickable and not listed as rows.
                    .Concat(mergeHost.Panel.FindControl<Canvas>("LayoutBar")!.Children.Select(static block => (MemoryCoverageSegmentViewModel)block.DataContext!)
                        .Where(static segment => segment.ContentRole == MemoryContentRole.Unmapped))
                    .SelectMany(static segment => segment.DisplayParts.Count > 0 ? segment.DisplayParts : [segment]).Where(static segment => segment.IsPrimaryContent).OrderBy(static segment => segment.RangeStart));
            Assert.False(mergeHost.Inline.IsVisible);
            Assert.All(OutputLayoutPanelTestHost.LinesOf(mergeHost.Panel), line => Assert.NotEmpty(AutomationProperties.GetName(line)!));
            Expander context = mergeHost.Panel.FindControl<Expander>("LayoutContext")!;
            context.IsExpanded = true;
            mergeHost.Render();
            MemoryCoverageSegmentViewModel[] unmapped = [.. originalModel.Segments.Where(static segment => segment.ContentRole == MemoryContentRole.Unmapped)];
            Assert.Equal([(0x35000L, 0x3C000L), (0x62000L, 0x80000L)],
                unmapped.Select(static segment => (segment.RangeStart!.Value, segment.RangeEndExclusive!.Value)));
            foreach (MemoryCoverageSegmentViewModel segment in unmapped)
            {
                Assert.Equal(MemoryWorkflowDisposition.Resolved, segment.Disposition);
                string?[] visible = [.. context.GetVisualDescendants().OfType<TextBlock>()
                    .Where(static block => block.IsEffectivelyVisible).Select(static block => block.Text)];
                Assert.Contains(segment.SourceFieldLabel, visible);
                Assert.Contains(segment.SourceLabel, visible);
                Assert.NotEmpty(segment.ProcessingFacts);
                Assert.All(segment.ProcessingFacts, fact =>
                {
                    Assert.Contains(fact.Label, visible);
                    Assert.Contains(fact.Value, visible);
                });
            }
            mergeHost.Shell.SelectedLanguage = darkChinese ? "English" : "Traditional Chinese";
            mergeHost.Render();
            Assert.Equal(mergeHost.Model.Segments.Where(static segment => segment.IsPrimaryContent).OrderBy(static segment => segment.RangeStart),
                mergeHost.Model.Rows.SelectMany(static row => row.Members)
                    .Concat(mergeHost.Panel.FindControl<Canvas>("LayoutBar")!.Children.Select(static block => (MemoryCoverageSegmentViewModel)block.DataContext!)
                        .Where(static segment => segment.ContentRole == MemoryContentRole.Unmapped))
                    .SelectMany(static segment => segment.DisplayParts.Count > 0 ? segment.DisplayParts : [segment]).Where(static segment => segment.IsPrimaryContent).OrderBy(static segment => segment.RangeStart));
            Assert.Equal(originalModel.Rows.SelectMany(static row => row.Members).Select(static row => (row.RangeStart, row.RangeEndExclusive, row.ContentRole)),
                mergeHost.Model.Rows.SelectMany(static row => row.Members).Select(static row => (row.RangeStart, row.RangeEndExclusive, row.ContentRole)));
            Assert.Contains(mergeHost.Model.Segments, static row => row.ContentRole == MemoryContentRole.Dp);
            Assert.Contains(mergeHost.Model.Segments, static row => row.ContentRole == MemoryContentRole.Tp);
            Assert.Contains(mergeHost.Model.Segments, static row => row.ContentRole == MemoryContentRole.Ldc);
            return;
        }
        using var workspace = TempWorkspace.Create("memory-legend");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace,
            width: 1180, height: 1040, dark: darkChinese, chinese: darkChinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51950";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        (string Slot, string Artifact)[] selectedInputs =
            [(CompositionSlotIds.ReplaceBase, "reference"), ("replace-ctrlram-normal", "normal")];
        foreach ((string slot, string artifact) in selectedInputs)
        {
            string path = workspace.Write($"{artifact}.bin", artifact == "reference"
                ? ShellViewModelTestBase.ReadCtrlRamReference() : ShellViewModelTestBase.ReadCtrlRamNormalSource());
            await host.Shell.WorkflowSession.SetSlotFileAsync(slot, path, TestContext.Current.CancellationToken);
        }
        await host.SettleAsync();
        OutputLayoutPanelModel original = host.Model;
        Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, host.Panel.Model);
        Assert.Contains(original.ContextRows, static row => row.ContentRole == MemoryContentRole.Dp);
        Assert.Contains(original.ContextRows, static row => row.ContentRole == MemoryContentRole.Tp);
        Assert.False(host.Inline.IsVisible);
        MemoryCoverageSegmentViewModel selected = original.Rows.SelectMany(static row => row.Members)
            .First(static segment => segment.IsSelectedForWrite);
        host.AssertDetails(selected);
        host.Shell.SelectedLanguage = darkChinese ? "English" : "Traditional Chinese";
        host.Render();
        Assert.Equal(original.RowSegments.Select(static row => (row.RangeStart, row.RangeEndExclusive, row.ContentRole)),
            host.Model.RowSegments.Select(static row => (row.RangeStart, row.RangeEndExclusive, row.ContentRole)));
        host.Capture($"nt51928-inline-replace-{darkChinese}");
        await host.Shell.WorkflowSession.ClearSlotFileAsync(selectedInputs[^1].Slot, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, host.Panel.Model);
        Assert.DoesNotContain(host.Model.RowSegments, static row => row.SourceSlotId == "replace-ctrlram-normal" &&
            row.IsSelectedForWrite);
    }

    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }
}
