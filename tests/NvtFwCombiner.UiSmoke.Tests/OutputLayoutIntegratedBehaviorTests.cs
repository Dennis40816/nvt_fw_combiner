using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real-page regressions for the shared display tree and its host navigation.</summary>
public sealed class OutputLayoutIntegratedBehaviorTests
{
    /// <summary>Selector-free Standard Merge renders the IC source fact without fabricating topology.</summary>
    [AvaloniaFact]
    public async Task StandardMergeDeviceLineRetainsTheDeclaredIcCountWithoutTopologySelection()
    {
        using var workspace = TempWorkspace.Create("layout-declared-count");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync("NT51951", "51951-dp-512k");
        MemoryLayoutSnapshot layout = host.Model.Layout!;
        IcPhysicalMapCompilationContext physical = Assert.IsType<IcPhysicalMapCompilationContext>(
            host.Shell.Merge.CurrentIssueSession!.ExactCapability!.CompiledComposition.V2Details.Provenance.Context);
        Assert.Null(physical.TopologySelection);
        Assert.Equal(1, physical.DeclaredChipCount);
        Assert.Equal(1, layout.ChipCount);
        Assert.Equal("NT51951 · 1 IC · 4 Mbit", host.Panel.FindControl<TextBlock>("LayoutDevice")!.Text);
    }

    /// <summary>A display binding failure cannot turn valid cascade firmware into a build blocker.</summary>
    [AvaloniaFact]
    public async Task InvalidDisplayBindingKeepsBuildReadinessAndRecoversOnReselection()
    {
        using var workspace = TempWorkspace.Create("layout-display-failure");
        bool failDisplay = true;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            firmwareInspectionDecorator: inner => new DelegatingFirmwareInspection(inner, displayProjector: display =>
                !failDisplay ? display : display with
                {
                    Regions = [.. display.Regions.Select(region =>
                    region.Role == CtrlRamRegionRole.DiffDlm ? region with { Start = region.Start + 1 } : region)]
                }));
        host.Shell.ShowHomeCommand.Execute(null);
        await CtrlRamCascadeMemoryLayoutTests.LoadCascadeAsync(host.Shell, "NT51951"); host.Render();
        Assert.True(host.Shell.Replace.CanBuildReplace, host.Shell.Replace.ReplaceReadinessStatus);
        Assert.Equal(OutputLayoutNoticeKind.Unavailable, host.Model.Notice!.Kind);
        Assert.False(host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!.IsEffectivelyVisible);
        Assert.Contains(host.Panel.FindControl<StackPanel>("LayoutNotice")!.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == host.Shell.Text.MemoryLayoutUnavailableDetail);
        failDisplay = false;
        FirmwareSlotViewModel reference = host.Shell.Replace.ReplaceBaseSlot;
        await host.Shell.WorkflowSession.SetSlotFileAsync(reference.SlotId, reference.FilePath!, TestContext.Current.CancellationToken);
        await host.Shell.Replace.Inspection.ActiveTask;
        host.Render();
        Assert.Null(host.Model.Notice);
        Assert.NotEmpty(host.Model.Nodes);
        Assert.True(host.Shell.Replace.CanBuildReplace);
    }

    /// <summary>Source overflow withdraws geometry, retains the complete reason and recovers after correction.</summary>
    [AvaloniaFact]
    public async Task SourceReadOverflowKeepsItsFullReasonAndRecovers()
    {
        using var workspace = TempWorkspace.Create("layout-source-overflow");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        mapping.SourceStartAddress = "0x2"; await host.SettleAsync();
        GeneralAuthoringAdmissionIssue issue = Assert.Single(host.Shell.Merge.GeneralMergeAdmission!.Issues,
            candidate => candidate.Code == GeneralAuthoringIssueCodes.SourceOutOfBounds);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
        Assert.Equal(
            string.Join(Environment.NewLine, host.Shell.Text.Get("MappingSourceOutOfBounds"),
                "Source 1 · source.bin: Source range: [0x2, 0x6). Input length: 4 bytes",
                host.Shell.Text.Get("MappingSourceOutOfBoundsAction")),
            host.Model.Notice.Reason);
        Assert.Equal(host.Shell.MergeBuildBlockerCard.Subject, host.Model.Notice.Title);
        Assert.Equal(issue.Code, host.Shell.MergeBuildBlockerCard.DiagnosticCode);
        Assert.Equal(host.Model.Notice.Reason, host.Shell.MergeBuildBlockerCard.VisibleText);
        Assert.False(host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!.IsEffectivelyVisible);
        mapping.SourceStartAddress = "0x0"; await host.SettleAsync();
        Assert.Null(host.Model.Notice);
        Assert.NotEmpty(host.Model.Nodes);
    }

    /// <summary>An Issues-only error does not count as a blocking input error for accepted geometry.</summary>
    [AvaloniaFact]
    public async Task IssuesOnlyErrorKeepsTheAcceptedLayoutAndItsInputCount()
    {
        using var workspace = TempWorkspace.Create("layout-issues-only");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralAuthoringAdmissionResult accepted = host.Shell.Merge.GeneralMergeAdmission!;
        string mappingId = Assert.Single(host.Shell.Merge.GeneralMergeMappings).MappingId;
        var refused = new GeneralAuthoringAdmissionResult(accepted.Draft, accepted.TrustedParentId,
            accepted.SavedRuleId, accepted.EffectiveLimits, accepted.InputResources, accepted.OccupancySegments,
            [new(GeneralAuthoringIssueCodes.TargetOutOfBounds, "mapping-target", "Mapping target exceeds the output.", [mappingId])], accepted.SavedRule);
        host.Shell.Merge.Issues.AcceptGeneral(host.Shell.Merge.CurrentIssueSession, refused);
        host.Shell.Merge.RefreshMergeMemoryMapState(refreshAuthoring: false); host.Render();
        Assert.Equal(1L, host.Shell.Merge.Issues.Projection.Model!.ErrorCount);
        Assert.Equal(0L, host.Model.BlockingInputIssueCount);
        Assert.Equal(0, host.Model.ErrorCount);
        Assert.Null(host.Model.Notice);
        Assert.True(host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!.IsEffectivelyVisible);
        Assert.NotEmpty(host.Model.Nodes);
    }

    /// <summary>Reselecting the same Standard input keeps the tree path, facts and issue coordinates.</summary>
    [AvaloniaFact]
    public async Task StandardReselectionKeepsTheOpenFileFactsAndIssueCoordinates()
    {
        using var workspace = TempWorkspace.Create("layout-standard-reselection");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        OutputLayoutPanelModel original = host.Model;
        OutputLayoutNodeViewModel tp = Assert.Single(original.Nodes, node => node.Node.File == MemoryArtifactKind.Tp);
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        tree.OpenPath = [tp.Id]; host.Render();
        FirmwareSlotViewModel dp = host.Shell.Merge.MergeSlots.Single(slot => slot.AddressSpaceId == CompositionAddressSpaceIds.DpInput);
        await host.Shell.WorkflowSession.SetSlotFileAsync(dp.SlotId, dp.FilePath!, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Equal([tp.Id], tree.OpenPath);
        ByteRange range = tp.Node.Ranges[0];
        host.Panel.SelectedIssueRanges = [new(tp.Node.AddressSpaceId, range.Start, range.Start + 1)]; host.Render();
        string[] path = [.. tree.OpenPath];
        await host.Shell.WorkflowSession.SetSlotFileAsync(dp.SlotId, dp.FilePath!, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.NotSame(original, host.Model);
        Assert.Equal(path, tree.OpenPath);
        OutputLayoutNodeViewModel current = Assert.Single(host.Model.Nodes, node => node.Id == tp.Id);
        Assert.Equal(tp.Node.Ranges, current.Node.Ranges);
        Assert.Equal(tp.Facts, current.Facts);
        Assert.Equal(tp.AccessibleName, current.AccessibleName);
        // The Issues projection owns the selection; the same coordinates must still open the same path.
        tree.OpenPath = [];
        host.Panel.SelectedIssueRanges = [new(tp.Node.AddressSpaceId, range.Start, range.Start + 1)]; host.Render();
        Assert.Equal(path, tree.OpenPath);
        host.Shell.IsReducedMotionEnabled = false; host.Render();
        host.Shell.IsReducedMotionEnabled = true; host.Render();
        Assert.Equal(path, tree.OpenPath);
    }

    /// <summary>A second selection withdraws accepted geometry before an older inspection can finish.</summary>
    [AvaloniaFact]
    public async Task MergeReselectionWithdrawsBeforeTheEarlierInspectionStops()
    {
        using var workspace = TempWorkspace.Create("layout-inspection-lifetime");
        StaleOutputLayoutTests.ControlledInspection? controlled = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            firmwareInspectionDecorator: inner => controlled = new(inner));
        await host.LoadStandardAsync();
        FirmwareSlotViewModel dp = host.Shell.Merge.MergeSlots.Single(slot => slot.AddressSpaceId == CompositionAddressSpaceIds.DpInput);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        controlled!.Intercept = async (_, result) =>
        {
            if (Interlocked.Increment(ref calls) == 1) { entered.SetResult(); await release.Task; }
            return result;
        };
        Task earlier = host.Shell.WorkflowSession.SetSlotFileAsync(dp.SlotId, dp.FilePath!, TestContext.Current.CancellationToken);
        Task? later = null;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            later = host.Shell.WorkflowSession.SetSlotFileAsync(dp.SlotId, dp.FilePath!, TestContext.Current.CancellationToken);
            Assert.False(earlier.IsCompleted);
            Assert.False(host.Shell.Merge.OutputLayout.Current.Panel!.CanShowMap);
        }
        finally { _ = release.TrySetResult(); await Task.WhenAll(earlier, later ?? Task.CompletedTask); }
        await host.SettleAsync();
        Assert.True(host.Model.CanShowMap); Assert.NotEmpty(host.Model.Nodes);
    }

    /// <summary>AB uses the same input facts for both two-level groupings and resets disclosures.</summary>
    [AvaloniaFact]
    public async Task AbGroupingSwitchUsesDeclaredBanksAndClearsOpenPath()
    {
        using var workspace = TempWorkspace.Create("layout-bank-grouping");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync();
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        OutputLayoutNodeViewModel dp = Assert.Single(host.Model.Nodes, node => node.Node.File == MemoryArtifactKind.DpAb);
        Assert.Equal(["dp-a-before-cmi", "a-cmi-dp-version", "dp-a-after-cmi", "dp-b-before-cmi", "b-cmi-dp-version", "dp-b-after-cmi"],
            dp.Children.Select(node => node.Node.Declaration!.RegionId));
        Assert.Equal(2, host.Model.BankNodes.Count);
        Assert.Equal(["Bank A", "Bank B"], host.Model.BankNodes.Select(node => node.DisplayName));
        // Each bank keeps the regions of a file that fall inside it, and names the shared DP file after itself.
        OutputLayoutNodeViewModel[] dpInBanks = [.. host.Model.BankNodes.Select(bank => Assert.Single(bank.Children, file => file.Node.File == MemoryArtifactKind.DpAb))];
        Assert.Equal(["DP A", "DP B"], dpInBanks.Select(node => node.DisplayName));
        Assert.Equal(dp.Children.Select(node => node.Node.Declaration!.RegionId),
            dpInBanks.SelectMany(file => file.Children).Where(node => node.Node.Kind == MemoryLayoutNodeKind.Region).Select(node => node.Node.Declaration!.RegionId));
        Assert.Equal(host.Model.Nodes.Sum(node => node.Length), host.Model.BankNodes.Sum(node => node.Length));
        tree.OpenPath = [tree.Nodes[0].Id]; host.Render();
        OutputLayoutBankSwitch selector = Assert.Single(host.Panel.GetVisualDescendants().OfType<OutputLayoutBankSwitch>());
        RadioButton byBank = Assert.Single(selector.GetVisualDescendants().OfType<RadioButton>(), button => Equals(button.Content, "By bank"));
        Assert.True(byBank.Focus());
        host.Press(PhysicalKey.ArrowRight);
        Assert.Empty(tree.OpenPath);
        Assert.All(tree.Nodes, node => Assert.Equal(MemoryLayoutNodeKind.Bank, node.Node.Kind));
        Assert.Contains(tree.Nodes[0].Children, node => node.DisplayName == "DP A");
    }

    /// <summary>AB rows and segments select the same stable file; issue ranges still navigate after resizing.</summary>
    [AvaloniaFact]
    public async Task EveryAbFileSelectsItsMappingAndIssueNavigationSurvivesResize()
    {
        using var workspace = TempWorkspace.Create("layout-ab-selection");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync();
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        for (int i = 0; i < tree.Nodes.Count; i++)
        {
            OutputLayoutNodeViewModel node = tree.Nodes[i];
            Button row = Assert.Single(tree.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("layoutNodeRow") && button.DataContext == node);
            row.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); host.Render();
            Assert.Equal([node.Id], tree.OpenPath);
            Button segment = Assert.Single(tree.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("layoutNodeSegment") && button.DataContext == node);
            Assert.Contains("selected", segment.Classes);
            segment.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); host.Render();
            Assert.Empty(tree.OpenPath);
        }
        OutputLayoutNodeViewModel dp = Assert.Single(tree.Nodes, node => node.Node.File == MemoryArtifactKind.DpAb);
        OutputLayoutNodeViewModel target = dp.Children[dp.Children.Count - 1];
        ByteRange range = target.Node.Ranges[0];
        foreach (int width in new[] { 960, 1280 })
        {
            tree.OpenPath = [];
            host.Window.Width = width;
            host.Panel.SelectedIssueRanges = [new("unrelated", 0, 1), new(target.Node.AddressSpaceId, range.Start, range.Start + 1)];
            host.Render();
            Assert.Equal([dp.Id, target.Id], tree.OpenPath);
            Assert.Equal(range, target.Node.Ranges[0]);
        }
    }

    /// <summary>Dummy DP still requires confirmation and publishes initialized gaps rather than a fabricated DP input.</summary>
    [AvaloniaFact]
    public async Task DummyDpConfirmationPublishesOnlyRealInputsAndInitialization()
    {
        using var workspace = TempWorkspace.Create("layout-dummy-dp");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync();
        await host.Shell.Merge.ToggleAbDummyDpCommand.ExecuteAsync(null); host.Render();
        Assert.True(host.Shell.Merge.IsAbDummyDpPromptOpen);
        Assert.False(host.Shell.Merge.UseDummyDpForAbMerge);
        host.Press(PhysicalKey.Escape);
        Assert.False(host.Shell.Merge.IsAbDummyDpPromptOpen);
        Assert.False(host.Shell.Merge.UseDummyDpForAbMerge);
        await host.Shell.Merge.ToggleAbDummyDpCommand.ExecuteAsync(null);
        await host.Shell.Merge.ConfirmAbDummyDpCommand.ExecuteAsync(null); await host.SettleAsync();
        Assert.True(host.Shell.Merge.UseDummyDpForAbMerge);
        Assert.DoesNotContain(host.Model.Nodes, node => node.Node.File == MemoryArtifactKind.DpAb);
        Assert.Contains(host.Model.Nodes, node => node.Node.Kind == MemoryLayoutNodeKind.Gap && node.IsHatched);
        Assert.Contains(host.Model.Nodes, node => node.IsHatched && node.Facts.Any(fact =>
            fact.Label == host.Shell.Text.MemoryInitializationLabel && fact.Value == "0xFF"));
        Assert.DoesNotContain(host.Shell.Merge.AbMergeSlots, slot => slot.SlotId == CompositionAddressSpaceIds.DpAbInput);
    }

    /// <summary>Published issue coordinates open the same mapping that the row and bar present.</summary>
    [AvaloniaFact]
    public async Task CustomizedMergeMappingAndProblemNavigationUseThePublishedTree()
    {
        using var workspace = TempWorkspace.Create("layout-mapping-navigation");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        OutputLayoutNodeViewModel mapping = Assert.Single(host.Model.Nodes, node => node.Node.Kind == MemoryLayoutNodeKind.Input);
        Assert.Contains("Source 1", mapping.DisplayName, StringComparison.Ordinal);
        Assert.Contains("source.bin", mapping.DisplayName, StringComparison.Ordinal);
        Assert.Equal(4, mapping.Length);
        OutputLayoutNodeViewModel[] gaps = [.. host.Model.Nodes.Where(node => node.Node.Kind == MemoryLayoutNodeKind.Gap)];
        Assert.NotEmpty(gaps);
        Assert.All(gaps,
            node => Assert.Contains(node.Facts, fact => fact.Label == "Initialization" && fact.Value == "0xFF"));
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => card.IsEffectivelyVisible && card.DataContext is GeneralMergeMappingViewModel);
        Assert.True(card.GetVisualDescendants().OfType<TextBox>().First().Focus());
        host.Render();
        OutputLayoutRowList selectedTree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        Assert.Equal([mapping.Id], selectedTree.OpenPath);
        selectedTree.OpenPath = [];
        host.Panel.SelectedIssueRanges = [new(mapping.Node.AddressSpaceId, 0x7000, 0x7004)];
        host.Render();
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        Assert.Equal([mapping.Id], tree.OpenPath);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "4 B" && text.IsEffectivelyVisible);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<OutputLayoutBankSwitch>(), control => control.IsEffectivelyVisible);
    }

    /// <summary>Rejected overlap mappings remain visible and problem buttons open the affected node.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConflictShowsBothSourcesExactOverlapAndNavigableProblems(bool dark)
    {
        using var workspace = TempWorkspace.Create("layout-conflict");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        await OutputLayoutVisualScreenshots.LoadOverlapAsync(host);
        host.Panel.Width = 360;
        string[] sourceNames =
        [
            "display-controller-production-calibration-revision-2026-12.bin",
            "touch-controller-production-calibration-revision-2026-12.bin",
        ];
        for (int i = 0; i < sourceNames.Length; i++)
        {
            GeneralMergeMappingViewModel mapping = host.Shell.Merge.GeneralMergeMappings[i];
            string path = workspace.PathFor(sourceNames[i]);
            File.Copy(mapping.FilePath!, path);
            await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, path, TestContext.Current.CancellationToken);
        }
        await host.SettleAsync();
        OutputLayoutNodeViewModel[] sources = [.. host.Model.Nodes.Where(node => node.Node.Kind == MemoryLayoutNodeKind.Input)];
        Assert.Equal(2, sources.Length);
        Assert.All(sources, source =>
        {
            Assert.True(source.HasProblem);
            Assert.NotEqual(sources[0].FillBrushKey, sources[1].FillBrushKey);
            Assert.Contains(source.Problems, fact => fact.Label == "Overlap" && fact.Value == "0x08000–0x0FFFF · 32 KiB");
            Assert.Contains(source.Problems, fact => fact.Label == "With" && fact.Value.Contains("Source", StringComparison.Ordinal));
        });
        string message = host.Shell.MergeBuildBlockerCard.VisibleText;
        Assert.All(sources, source => Assert.Contains(source.DisplayName, message, StringComparison.Ordinal));
        Assert.Contains("[0x8000, 0x10000)", message, StringComparison.Ordinal);
        Assert.EndsWith(host.Shell.Text.Get("MappingTargetIntersectionAction"), message, StringComparison.Ordinal);
        StackPanel problems = host.Panel.FindControl<StackPanel>("LayoutProblems")!;
        TextBlock problemText = Assert.Single(problems.GetVisualDescendants()
            .OfType<TextBlock>(), text => text.Text?.Contains("0x08000–0x0FFFF", StringComparison.Ordinal) == true);
        Assert.Equal(FontFeatureCollection.Parse("-calt,-liga"), problemText.FontFeatures);
        Assert.All(sourceNames, name => Assert.Contains(name, problemText.Text, StringComparison.Ordinal));
        Button problem = Assert.Single(problems.Children.OfType<Button>());
        Rect buttonBounds = host.Bounds(problem);
        Assert.True(buttonBounds.Height > 52);
        Assert.True(problemText.TextLayout.TextLines.Count >= 3);
        Assert.True(buttonBounds.Top > host.Bounds(problems).Top);
        Assert.True(host.Bounds(host.Panel).Contains(buttonBounds));
        double titleLeft = host.Bounds(host.Panel.FindControl<TextBlock>("LayoutTitle")!).Left;
        Assert.All(problem.GetVisualDescendants().OfType<TextBlock>(), block =>
        {
            Rect bounds = host.Bounds(block);
            Assert.True(buttonBounds.Contains(bounds));
            Assert.Equal(titleLeft, bounds.Left + block.Padding.Left + block.TextLayout.TextLines[0].Start, 0.5);
            Assert.InRange(block.TextLayout.Width, 1, bounds.Width + 0.5);
            Assert.InRange(block.TextLayout.Height, 1, bounds.Height + 0.5);
            // Avalonia's TextBlock appends one TextEndOfParagraph run to the final line.
            const int endOfParagraphLength = 1;
            Assert.Equal(block.Text!.Length + endOfParagraphLength, block.TextLayout.TextLines.Sum(line => line.Length));
            Assert.All(block.TextLayout.TextLines, line => Assert.False(line.HasCollapsed));
        });
        ContentPresenter presenter = Assert.Single(problem.GetVisualDescendants().OfType<ContentPresenter>(),
            item => item.Name == "PART_ContentPresenter");
        Assert.True(problem.Focus(NavigationMethod.Tab));
        host.Render();
        Assert.Equal(new Thickness(2), presenter.BorderThickness);
        Assert.Same(problem.FindResource(problem.ActualThemeVariant, "NfcToolAccentBorderStrongBrush"), presenter.BorderBrush);

        _ = host.Window.FocusManager?.Focus(null);
        problem.BringIntoView();
        host.Render();
        Point center = host.Bounds(problem).Center;
        host.Window.MouseMove(center);
        host.Render();
        Assert.Same(problem.FindResource(problem.ActualThemeVariant, "NfcDangerSurfaceMutedBrush"), presenter.Background);
        host.Window.MouseDown(center, MouseButton.Left);
        host.Render();
        Assert.Same(problem.FindResource(problem.ActualThemeVariant, "NfcTextActionDangerPressedBrush"), presenter.Background);
        host.Window.MouseUp(center, MouseButton.Left);
        host.Window.MouseMove(new Point(1, 1));
        host.Render();
        Assert.DoesNotContain(":focus-visible", problem.Classes);
        Assert.Same(problem.FindResource(problem.ActualThemeVariant, "NfcTextActionDangerRestBrush"), presenter.BorderBrush);
        Assert.Equal([sources[0].Id], host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!.OpenPath);
    }

    /// <summary>Replace shows only CtrlRAM runs with declared names and a localized terminal result.</summary>
    [AvaloniaFact]
    public async Task ReplaceLeavesShowNamesSourcesAndResultsWithoutOuterGaps()
    {
        using var workspace = TempWorkspace.Create("layout-replace-facts");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadCtrlRamAsync();
        OutputLayoutNodeViewModel root = Assert.Single(host.Model.Nodes);
        FirmwareSlotViewModel selected = Assert.Single(host.Shell.Replace.ReplaceSlots, slot => slot.HasFile && slot.SlotId != "replace-base");
        Assert.Equal(selected.Title, root.DisplayName);
        Assert.Equal(selected.SlotId, root.Node.SourceSlotId);
        Assert.Equal("NfcMemoryCtrlRamNfFillBrush", root.FillBrushKey);
        Assert.Equal([new ByteRange(0x22C00, 0xB00)], root.Node.Ranges);
        Assert.All(root.Node.Coverage, segment => Assert.False(segment.IsReferenceContent));
        Assert.Equal(host.Model.Nodes.Sum(node => node.Length), host.Model.DisplayCapacity);
        Assert.Equal(host.Shell.Replace.ReplaceSlots.Count(slot => slot.IsInputInspectionWarning), host.Model.WarningCount);
        Assert.Equal(host.Shell.Replace.ReplaceSlots.Count(slot => slot.IsSemanticStateError), host.Model.ErrorCount);
        Assert.False(host.Model.CanRequestIssue);
        Assert.Empty(root.Children);
        Assert.Equal("NF CtrlRAM", root.DisplayName);
        Assert.Contains(root.Facts, fact => fact.Label == "Result" && fact.Value == "Replaced");
        Assert.DoesNotContain(root.Facts, fact => fact.Label == "Path");
        Assert.DoesNotContain(root.Facts, fact => fact.Value.Contains("Region:", StringComparison.Ordinal));
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        Button row = Assert.Single(tree.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("layoutNodeRow"));
        row.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); host.Render();
        Assert.Equal([root.Id], tree.OpenPath);
        Assert.Contains("selected", Assert.Single(tree.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("layoutNodeSegment")).Classes);
        _ = Assert.Single(tree.GetVisualDescendants().OfType<OutputLayoutBar>());
        Assert.Contains(tree.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "Replaced");
        Assert.Contains(root.Facts, fact => fact.Label == "From" && fact.Value == selected.Title);
        Assert.Contains(root.Facts, fact => fact.Label == "Bytes" && fact.Value == root.Length.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
    }
}
