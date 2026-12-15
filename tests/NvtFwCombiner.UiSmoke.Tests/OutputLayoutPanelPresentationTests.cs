// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Layered panel presentation consumes existing typed coverage facts without a page.</summary>
public sealed class OutputLayoutPanelPresentationTests
{
    /// <summary>The published bank selector renders both host labels and invokes only the supplied command.</summary>
    [AvaloniaFact]
    public void BankSnapshotUsesHostLabelsAndCommand()
    {
        bool? selected = null;
        OutputLayoutPanelModel model = new([OutputLayoutPanelTestHost.Slice(0, 100, "Overview")],
            bank: new(false, "A · selected", "B · kept", new RelayCommand<bool>(value => selected = value)));
        using var host = new OutputLayoutPanelTestHost(model);
        OutputLayoutBankSwitch bank = Assert.Single(host.Panel.GetVisualDescendants().OfType<OutputLayoutBankSwitch>());
        Assert.Equal("A · selected", bank.BankALabel);
        Assert.Equal("B · kept", bank.BankBLabel);
        bank.IsViewingBankB = true;
        Assert.Equal(true, selected);
    }

    /// <summary>Overview geometry and physical CtrlRAM rows may come from separate typed publication lists.</summary>
    [AvaloniaFact]
    public void OverviewRailRetainsPhysicalRowsAndTheirOriginalLaneFacts()
    {
        var text = ShellTextResources.For(ShellLanguage.English);
        MemoryCoverageSegmentViewModel overview = OutputLayoutPanelTestHost.Slice(0, 1000, "Section overview",
            MemoryWorkflowDisposition.Resolved);
        MemoryCoverageSegmentViewModel physical = OutputLayoutPanelTestHost.Slice(100, 300, "Normal CtrlRAM",
            MemoryWorkflowDisposition.WillReplace, slot: "normal", contentRole: MemoryContentRole.CtrlRam);
        MemoryCoverageSegmentViewModel second = OutputLayoutPanelTestHost.Slice(300, 500, "VN CtrlRAM",
            MemoryWorkflowDisposition.WillReplace, slot: "vn", contentRole: MemoryContentRole.CtrlRam);
        MemoryCoverageLogicalItemViewModel firstItem = new("normal", [physical], text);
        MemoryCoverageLogicalItemViewModel secondItem = new("vn", [second], text);
        MemoryFocusLaneViewModel lane = Assert.Single(MemoryFocusLaneViewModel.Create([firstItem, secondItem], text));
        OutputLayoutPanelModel model = new([overview], rowSegments: [physical, second],
            focusLanes: [lane]);
        using var host = new OutputLayoutPanelTestHost(model);
        Assert.Same(overview, Assert.Single(host.Bar.Children).DataContext);
        _ = Assert.Single(host.Lines);
        Assert.Equal(2, model.Rows.Count);
        Assert.Equal("Normal CtrlRAM", model.Rows[0].Members[0].DisplayTitle);
        host.Click(host.Lines[0]);
        CtrlRamZoomBar zoom = Assert.Single(host.Inline
            .GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.Same(lane, zoom.Lane);
        zoom.SelectedIndex = 1;
        host.Layout();
        Assert.True(host.Inline.IsVisible);
        Assert.Contains("active", host.Mapping(1).Classes);
        Assert.DoesNotContain("active", host.Mapping(0).Classes);
        Assert.Contains("VN CtrlRAM", AutomationProperties.GetName(host.Mapping(1)), StringComparison.Ordinal);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.1").Focus(NavigationMethod.Tab));
        host.Panel.Labels = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        host.Layout();
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.1").IsFocused);
        Assert.Equal(1, Assert.Single(host.Inline.GetVisualDescendants().OfType<CtrlRamZoomBar>()).SelectedIndex);
        Assert.Contains("active", host.Mapping(1).Classes);
        host.Key(Key.Escape, PhysicalKey.Escape);
        Assert.True(host.Lines[0].IsFocused);
    }

    /// <summary>Adjacent preserved bytes from one artifact keep the explicit lane boundary and its zoom target.</summary>
    [AvaloniaFact]
    public void ExplicitLaneRowsDoNotCoalesceIntoAdjacentReferenceContext()
    {
        var text = ShellTextResources.For(ShellLanguage.English);
        MemoryCoverageSegmentViewModel context = OutputLayoutPanelTestHost.Slice(0, 100, "TP",
            MemoryWorkflowDisposition.Kept, artifact: "reference", contentRole: MemoryContentRole.Tp);
        MemoryCoverageSegmentViewModel physical = OutputLayoutPanelTestHost.Slice(100, 200, "Normal CtrlRAM",
            MemoryWorkflowDisposition.Kept, artifact: "reference", contentRole: MemoryContentRole.CtrlRam);
        MemoryFocusLaneViewModel lane = Assert.Single(MemoryFocusLaneViewModel.Create(
            [new MemoryCoverageLogicalItemViewModel("normal", [physical], text)], text));
        OutputLayoutPanelModel model = new([context, physical], rowSegments: [context, physical],
            focusLanes: [lane]);
        using OutputLayoutPanelTestHost host = new(model);
        Assert.Equal(2, model.Rows.Count);
        Assert.Same(context, model.Rows[0].Members[0]);
        Assert.Same(physical, model.Rows[1].Members[0]);
        host.Click(Assert.Single(host.Lines));
        CtrlRamZoomBar zoom = Assert.Single(host.Inline
            .GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.Equal(0, zoom.SelectedIndex);
        Assert.Equal(100, zoom.Lane!.Start);
        Assert.Equal(200, zoom.Lane.EndExclusive);
    }

    /// <summary>Unclassified primary facts remain in a neutral list, and different spaces suppress a false shared scale.</summary>
    [AvaloniaFact]
    public void DifferentAddressSpacesKeepCompleteContextRowsWithoutSharedScale()
    {
        OutputLayoutPanelModel model = new([
            OutputLayoutPanelTestHost.Slice(0, 100, "First space", MemoryWorkflowDisposition.Resolved, space: "flash"),
            OutputLayoutPanelTestHost.Slice(0, 100, "Second space", MemoryWorkflowDisposition.Resolved, space: "ram"),
        ]);
        using var host = new OutputLayoutPanelTestHost(model);
        Assert.Equal(2, model.Rows.Count);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
        Assert.True(host.Panel.FindControl<TextBlock>("LayoutScaleUnavailable")!.IsVisible);
        Assert.Contains("First space", AutomationProperties.GetName(host.Mapping(0)), StringComparison.Ordinal);
        Assert.Contains("Second space", AutomationProperties.GetName(host.Mapping(1)), StringComparison.Ordinal);
    }

    /// <summary>Passive mappings display common states and exceptions.</summary>
    [AvaloniaFact]
    public void MappingsCarryStatesAndDiagnosticBadges()
    {
        using var host = new OutputLayoutPanelTestHost(new([
            OutputLayoutPanelTestHost.Slice(0, 100, "Write"),
            OutputLayoutPanelTestHost.Slice(100, 200, "Kept", MemoryWorkflowDisposition.Kept),
            OutputLayoutPanelTestHost.Slice(200, 300, "Blank", MemoryWorkflowDisposition.Blank),
            OutputLayoutPanelTestHost.Slice(300, 400, "Warning", severity: MemoryDiagnosticSeverity.Warning),
            OutputLayoutPanelTestHost.Slice(400, 500, "Conflict", severity: MemoryDiagnosticSeverity.Error, role: MemoryCoverageFillRole.Conflict),
            OutputLayoutPanelTestHost.Slice(500, 600, "Observed", observed: MemoryObservedChange.Changed),
            OutputLayoutPanelTestHost.Slice(600, 700, "Observed", observed: MemoryObservedChange.Unchanged)]));
        Assert.Contains(host.Mapping(1).GetVisualDescendants().OfType<Border>(),
            static border => border.IsEffectivelyVisible && border.Background is DrawingBrush);
        Assert.Equal(["Will write", "Kept from base", "Not written", "Warning", "Conflict", "Changed", "Unchanged"],
            host.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.Classes.Contains("outputLayoutBadge") && text.IsEffectivelyVisible).Select(static text => text.Text));
    }

    /// <summary>Partial runs use the shared projection and retain one row with mixed parts.</summary>
    [AvaloniaFact]
    public void PartialArtifactRunShowsAnExceptionBadgeAndOneEntry()
    {
        using var host = new OutputLayoutPanelTestHost(new([
            OutputLayoutPanelTestHost.Slice(0, 100, "BIN", MemoryWorkflowDisposition.WillReplace, artifact: "same"),
            OutputLayoutPanelTestHost.Slice(100, 200, "BIN", MemoryWorkflowDisposition.Kept, artifact: "same")],
            writeDisposition: MemoryWorkflowDisposition.WillReplace));
        Assert.Equal("Partial", Assert.Single(host.Mapping(0).GetVisualDescendants().OfType<TextBlock>(),
            static text => text.Classes.Contains("outputLayoutBadge")).Text);
        _ = Assert.Single(host.Lines);
        _ = Assert.Single(host.Panel.Model!.Rows);
    }

    /// <summary>A supporting region keeps its place on the bar without drawing or taking focus.</summary>
    [AvaloniaFact]
    public void SupportingRegionStaysBlankOnTheBar()
    {
        var header = new MemoryCoverageSegmentViewModel("0x00190-0x00257", "Header", "Header detail.",
            MemoryCoverageFillRole.Neutral, 200, rangeStart: 400, rangeEndExclusive: 600, addressSpaceId: "flash",
            isPrimaryContent: false);
        using var host = new OutputLayoutPanelTestHost(new([
            OutputLayoutPanelTestHost.Slice(0, 400, "DP"), header, OutputLayoutPanelTestHost.Slice(600, 1000, "TP")]));
        Border blank = Assert.IsType<Border>(host.Bar.Children[1]);
        Assert.Null(blank.Child);
        Assert.False(blank.Focusable);
        Assert.InRange(Math.Abs(blank.Bounds.Width - (host.Bar.Bounds.Width * 0.2)), 0, 0.5);
    }

    /// <summary>Warnings/errors are supplied counts and never inferred from segment text.</summary>
    [AvaloniaTheory]
    [InlineData(0, 0, "", false)]
    [InlineData(1, 0, "1 warning", true)]
    [InlineData(2, 1, "1 error · 2 warnings", true)]
    public void OnlyPositiveHostIssueCountsShowOneLine(int warnings, int errors, string expected, bool visible)
    {
        using var host = new OutputLayoutPanelTestHost(new([
            OutputLayoutPanelTestHost.Slice(0, 100, "Warning Conflict blocked unchanged")], warningCount: warnings, errorCount: errors));
        TextBlock line = host.Panel.FindControl<TextBlock>("LayoutIssues")!;
        Assert.Equal(expected, line.Text);
        Assert.Equal(visible, line.IsVisible);
        Assert.Contains("Will write", AutomationProperties.GetName(host.Mapping(0)), StringComparison.Ordinal);
    }

    /// <summary>Waiting and blocked states preserve complete opaque reasons and suppress address geometry.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PendingStatesDisplayTheFullHostReasonInADashedFrame(bool blocked)
    {
        const string reason = "First reason line.\nSecond reason line with the entire input failure and next action.";
        using var host = new OutputLayoutPanelTestHost(new(OutputLayoutPanelTestHost.Example().Segments,
            notice: new(blocked ? OutputLayoutNoticeKind.Blocked : OutputLayoutNoticeKind.Waiting, "Host status", reason)));
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
        Assert.Empty(host.Bar.Children);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == reason);
        Assert.Equal([3d, 3d], Assert.Single(host.Panel.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Rectangle>()).StrokeDashArray);
    }

    /// <summary>Replacing a localized publication updates both component chrome and the supplied row strings.</summary>
    [AvaloniaFact]
    public void LanguageSwitchUpdatesLabelsWithoutLosingExpandedRows()
    {
        using var host = new OutputLayoutPanelTestHost();
        host.Click(host.Lines[0]);
        host.Panel.Labels = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        host.Panel.Model = OutputLayoutPanelTestHost.Example(ShellLanguage.ChineseTraditional);
        host.Layout();
        Assert.Equal("輸出配置", host.Panel.FindControl<TextBlock>("LayoutTitle")!.Text);
        Assert.Contains("將寫入", AutomationProperties.GetName(host.Mapping(0)), StringComparison.Ordinal);
        Assert.Equal("技術細節", AutomationProperties.GetName(host.Technical));
        Assert.Equal("技術細節", host.Panel.FindControl<Expander>("LayoutContext")!.Header);
        Assert.True(host.Inline.IsVisible);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), static text => text.IsEffectivelyVisible && text.Text == "目標位址");
    }
}
