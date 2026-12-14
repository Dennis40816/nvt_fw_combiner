using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measure the production bar independently of pending displays, Issues and layout passes.</summary>
public sealed class OutputLayoutBuildTests
{
    /// <summary>Re-selecting Normal withdraws the previous write plan before inspection completes.</summary>
    [AvaloniaTheory]
    [InlineData("NT51951", "replace-ctrlram-normal")]
    [InlineData("NT51927", "replace-ctrlram-normal-master")]
    public async Task NormalReselectionBuildsOneAcceptedBar(string ic, string slotId)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1180, 1040);
        if (ic == "NT51927") { await host.LoadThreeChipAsync(); }
        else
        {
            host.Shell.ShowHomeCommand.Execute(null);
            await CtrlRamCascadeMemoryLayoutTests.LoadCascadeAsync(host.Shell, ic);
            await host.SettleAsync();
        }
        FirmwareSlotViewModel normal = Assert.Single(host.Shell.Replace.ReplaceSlots, slot => slot.SlotId == slotId);
        await CheckReselectionAsync(host.Panel, host.Shell, normal, host.SettleAsync);
        Assert.NotEmpty(host.Shell.Replace.CtrlRamFocusLanes);
    }

    /// <summary>A planned Merge range is not an accepted inspection result.</summary>
    [AvaloniaTheory]
    [InlineData(CompositionSlotIds.MergeDp)]
    [InlineData(CompositionAddressSpaceIds.DpAbInput)]
    public async Task MergeReselectionWithdrawsOnceAndPublishesOneAcceptedBar(string slotId)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1180, 1040);
        FirmwareSlotViewModel dp = await LoadDpAsync(host, slotId);
        List<OutputLayoutPublication> publications = Observe(host.Shell.Merge.OutputLayout);
        await CheckReselectionAsync(host.Panel, host.Shell, dp, host.SettleAsync);
        Assert.Collection(publications,
            withdrawal => Assert.False(withdrawal.Panel!.CanShowMap),
            final =>
            {
                Assert.True(final.Panel!.CanShowMap);
                Assert.Same(final.Panel, host.Model);
            });
    }

    /// <summary>Moving an accepted BIN reuses its content and publishes the new layout without a pending panel.</summary>
    [AvaloniaFact]
    public async Task CustomizedMergeTargetEditPublishesOnceWithoutWithdrawal()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        MergePresentationViewModel merge = host.Shell.Merge;
        GeneralMergeMappingViewModel mapping = Assert.Single(merge.GeneralMergeMappings);
        _ = Assert.NotNull(mapping.AcceptedFileStamp);
        List<OutputLayoutPublication> publications = Observe(merge.OutputLayout);
        Func<int> builds = ObserveBarBuilds(host.Panel.FindControl<Canvas>("LayoutBar")!);

        mapping.TargetStartAddress = "0x7100";
        Assert.True(merge.Inspection.ActiveTask.IsCompletedSuccessfully);
        await host.SettleAsync();

        Assert.DoesNotContain(publications, static item => !item.Panel!.CanShowMap);
        Assert.Same(Assert.Single(publications).Panel, host.Model);
        Assert.Equal(0x7100, Assert.Single(host.Model.Segments, static segment => segment.IsSelectedForWrite).RangeStart);
        Assert.Equal(1, builds());
    }

    /// <summary>The withdrawal removes the controls, but the same TP row keeps its disclosure.</summary>
    [AvaloniaFact]
    public async Task StandardMergeReselectingSameDpKeepsTpDetailsOpen()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        FirmwareSlotViewModel dp = await LoadDpAsync(host, CompositionSlotIds.MergeDp);
        MemoryCoverageSegmentViewModel Tp()
        {
            return Assert.Single(host.Model.Segments,
            static segment => segment.IsPrimaryContent && segment.ContentRole == MemoryContentRole.Tp);
        }

        host.Open(Tp());
        Avalonia.Size size = OutputLayoutPanelTestHost.Body(host.RowFor(Tp())).Bounds.Size;

        await host.Shell.WorkflowSession.SetSlotFileAsync(dp.SlotId, dp.FilePath!, TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Control restored = OutputLayoutPanelTestHost.Body(host.RowFor(Tp()));
        Assert.True(restored.IsEffectivelyVisible);
        Assert.Equal(size, restored.Bounds.Size);
    }

    /// <summary>Both failed reads and cancellations replace the withdrawn panel with current errors.</summary>
    [AvaloniaTheory]
    [InlineData(CompositionSlotIds.MergeDp, MemoryInputAvailabilityIssue.InspectionFailed)]
    [InlineData(CompositionSlotIds.MergeDp, MemoryInputAvailabilityIssue.ContentChanged)]
    [InlineData(CompositionAddressSpaceIds.DpAbInput, MemoryInputAvailabilityIssue.InspectionFailed)]
    [InlineData(CompositionAddressSpaceIds.DpAbInput, MemoryInputAvailabilityIssue.ContentChanged)]
    public async Task InterruptedMergeReselectionPublishesTerminalErrorsOnce(string slotId, MemoryInputAvailabilityIssue issue)
    {
        using var workspace = TempWorkspace.CreateShort();
        StaleOutputLayoutTests.ControlledInspection? controlled = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            firmwareInspectionDecorator: inner => controlled = new(inner));
        FirmwareSlotViewModel dp = await LoadDpAsync(host, slotId);
        MergePresentationViewModel merge = host.Shell.Merge;
        List<OutputLayoutPublication> publications = Observe(merge.OutputLayout);
        if (issue == MemoryInputAvailabilityIssue.ContentChanged)
        {
            controlled!.Intercept = (_, result) => Task.FromResult(new FirmwareInspectionBatchResult(
                result.InspectionsById, result.FileStamps, [dp.FilePath!]));
        }

        Task inspection = host.Shell.WorkflowSession.SetSlotFileAsync(slotId, dp.FilePath!, TestContext.Current.CancellationToken);
        Assert.True(dp.IsInputInspectionPending);
        OutputLayoutPublication withdrawal = Assert.Single(publications);
        Assert.False(withdrawal.Panel!.CanShowMap);
        publications.Clear();
        if (issue == MemoryInputAvailabilityIssue.InspectionFailed)
        {
            await merge.Inspection.CancelAsync(TestContext.Current.CancellationToken);
        }
        await inspection;
        await host.SettleAsync();

        Assert.Equal(issue, dp.InputAvailabilityIssue);
        if (issue == MemoryInputAvailabilityIssue.ContentChanged)
        {
            Assert.Contains("input.artifact.changed-during-inspection", merge.Inspection.Loading.Detail, StringComparison.Ordinal);
        }
        Assert.Same(Assert.Single(publications).Panel, host.Model);
        Assert.True(host.Model.ErrorCount > 0);
        Assert.Equal(merge.MergeSlots.Count(static slot => slot.IsSemanticStateError), host.Model.ErrorCount);
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
    }

    /// <summary>A reselection withdraws at once, even while an earlier inspection has not stopped yet.</summary>
    [AvaloniaTheory]
    [InlineData(CompositionSlotIds.MergeDp)]
    [InlineData(CompositionAddressSpaceIds.DpAbInput)]
    public async Task MergeReselectionWithdrawsBeforeTheEarlierInspectionStops(string slotId)
    {
        using var workspace = TempWorkspace.CreateShort();
        StaleOutputLayoutTests.ControlledInspection? controlled = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            firmwareInspectionDecorator: inner => controlled = new(inner));
        FirmwareSlotViewModel dp = await LoadDpAsync(host, slotId);
        MergePresentationViewModel merge = host.Shell.Merge;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        controlled!.Intercept = async (_, result) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                entered.SetResult();
                await release.Task;
            }
            return result;
        };
        Task earlier = host.Shell.WorkflowSession.SetSlotFileAsync(slotId, dp.FilePath!, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        List<OutputLayoutPublication> publications = Observe(merge.OutputLayout);

        Task later = host.Shell.WorkflowSession.SetSlotFileAsync(slotId, dp.FilePath!, TestContext.Current.CancellationToken);

        Assert.False(earlier.IsCompleted);
        Assert.False(Assert.Single(publications).Panel!.CanShowMap);
        release.SetResult();
        await Task.WhenAll(earlier, later);
        await host.SettleAsync();
        Assert.Equal(2, publications.Count);
        Assert.True(publications[^1].Panel!.CanShowMap);
        Assert.Same(publications[^1].Panel, host.Model);
    }

    private static async Task<FirmwareSlotViewModel> LoadDpAsync(MergeOutputLayoutTestHost host, string slotId)
    {
        if (slotId == CompositionSlotIds.MergeDp) { await host.LoadStandardAsync(); }
        else { await host.LoadAbAsync(); }
        return Assert.Single(host.Shell.Merge.MergeSlots, slot => slot.SlotId == slotId);
    }

    private static List<OutputLayoutPublication> Observe(OutputLayoutPresentationViewModel layout)
    {
        List<OutputLayoutPublication> publications = [];
        layout.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(layout.Current)) { publications.Add(layout.Current); }
        };
        return publications;
    }

    private static Func<int> ObserveBarBuilds(Canvas bar)
    {
        int builds = 0;
        bar.Children.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Add && change.NewStartingIndex == 0) { builds++; }
        };
        return () => builds;
    }

    private static async Task CheckReselectionAsync(OutputLayoutPanel panel, MainWindowViewModel shell,
        FirmwareSlotViewModel slot, Func<Task> settle)
    {
        Canvas bar = panel.FindControl<Canvas>("LayoutBar")!;
        Assert.NotEmpty(bar.Children);
        Func<int> builds = ObserveBarBuilds(bar);
        int withdrawals = 0, issues = 0, textChanges = 0, layouts = 0;
        bool populated = true;
        bar.Children.CollectionChanged += (_, change) =>
        {
            if (populated && bar.Children.Count == 0) { withdrawals++; }
            populated = bar.Children.Count > 0;
        };
        panel.PropertyChanged += (_, change) =>
        {
            if (change.Property == OutputLayoutPanel.IssueSnapshotProperty) { issues++; }
        };
        panel.FindControl<TextBlock>("LayoutIssues")!.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.TextProperty) { textChanges++; }
        };
        bar.LayoutUpdated += (_, _) => layouts++;

        Task inspection = shell.WorkflowSession.SetSlotFileAsync(slot.SlotId, slot.FilePath!, TestContext.Current.CancellationToken);
        Assert.Empty(bar.Children);
        Assert.Equal(0, builds());
        await inspection;
        await settle();
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"Builds={builds()}, withdrawals={withdrawals}, Issues refreshes={issues}, text changes={textChanges}, LayoutUpdated={layouts}");
        Assert.NotEmpty(bar.Children);
        Assert.Equal(1, withdrawals);
        Assert.Equal(1, builds());
    }

    /// <summary>The selected bank owns the only overview and a view switch keeps the full coverage groups.</summary>
    [AvaloniaFact]
    public async Task BankSwitchKeepsGroupsAndPublishesOneOverview()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
        ReplacePresentationViewModel replace = host.Shell.Replace;
        int overviews = 0;
        replace.CtrlRamOverview.CollectionChanged += (_, _) => overviews++;
        replace.RefreshReplaceMemoryMapState();
        Assert.Equal(1, overviews);
        MemoryCoverageGroupViewModel[] groups = [.. replace.ReplaceCoverageGroups];
        Assert.NotEmpty(groups);
        replace.IsViewingCtrlRamBankB = true;
        host.Render();
        Assert.Equal(2, overviews);
        Assert.Equal(groups, replace.ReplaceCoverageGroups);
        Assert.Equal("0x40000", host.Model.StartAddress);
    }

    /// <summary>A render turn takes the latest geometry and subsequent text changes keep the blocks.</summary>
    [AvaloniaFact]
    public void LatestModelWinsAndTextRefreshKeepsTheBar()
    {
        using var host = new OutputLayoutPanelTestHost();
        Func<int> builds = ObserveBarBuilds(host.Bar);
        host.Panel.Model = new([OutputLayoutPanelTestHost.Slice(0, 80, "First")]);
        host.Panel.Model = new([OutputLayoutPanelTestHost.Slice(0, 100, "Latest")]);
        host.Layout();
        Control block = Assert.Single(host.Bar.Children);
        Assert.Equal("Latest", Assert.IsType<MemoryCoverageSegmentViewModel>(block.DataContext).DisplayTitle);
        host.Panel.Labels = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        host.Panel.Model = new([OutputLayoutPanelTestHost.Slice(0, 100, "Updated")], warningCount: 1);
        host.Layout();
        Assert.Same(block, Assert.Single(host.Bar.Children));
        Assert.Equal("Updated", Assert.IsType<MemoryCoverageSegmentViewModel>(block.DataContext).DisplayTitle);
        Assert.Equal("1 則警告", host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
        Assert.Equal(1, builds());

        host.Panel.Model = OutputLayoutPanelTestHost.Example();
        host.Panel.Model = new([], notice: new(OutputLayoutNoticeKind.Unavailable, "Unavailable", "No preview"));
        Assert.Empty(host.Bar.Children);
        host.Layout();
        Assert.Empty(host.Bar.Children);
        Assert.Equal(1, builds());
    }
}
