// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Protects the standalone CtrlRAM lane geometry, interaction and absent-data contract.</summary>
public sealed partial class CtrlRamZoomBarTests
{
    /// <summary>Address lengths, rather than legacy bar weights or label widths, determine physical geometry.</summary>
    [AvaloniaFact]
    public void SliceBoundsAreProportionalToThePublishedAddresses()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        Button nf = host.Find<Button>("CtrlRamZoom.Slice.0");
        Button normal = host.Find<Button>("CtrlRamZoom.Slice.1");
        Button vn = host.Find<Button>("CtrlRamZoom.Slice.2");
        Assert.InRange(Math.Abs(nf.Bounds.Width - (host.Rail.Bounds.Width * 0.25)), 0, 1);
        Assert.InRange(Math.Abs(normal.Bounds.Width - (host.Rail.Bounds.Width * 0.5)), 0, 1);
        Assert.InRange(Math.Abs(vn.Bounds.Width - (host.Rail.Bounds.Width * 0.25)), 0, 1);
        Assert.InRange(Math.Abs(nf.Bounds.Right - normal.Bounds.Left), 0, 1);
        Assert.InRange(Math.Abs(normal.Bounds.Right - vn.Bounds.Left), 0, 1);
        Assert.Equal(host.Rail.Bounds.Width, vn.Bounds.Right, precision: 3);
    }

    /// <summary>Physical fragments keep their original fill and kept pattern inside a single logical slice.</summary>
    [AvaloniaFact]
    public void MixedPhysicalPartsRetainTheirExactGeometryAndKeptPattern()
    {
        var text = ShellTextResources.For(ShellLanguage.English);
        MemoryCoverageSegmentViewModel kept = OutputLayoutPanelTestHost.Slice(0x1000, 0x1080, "Reference",
            MemoryWorkflowDisposition.Kept, role: MemoryCoverageFillRole.CtrlRamNf, weight: 1, contentRole: MemoryContentRole.CtrlRam);
        MemoryCoverageSegmentViewModel write = OutputLayoutPanelTestHost.Slice(0x1080, 0x1400, "Replacement",
            MemoryWorkflowDisposition.WillReplace, role: MemoryCoverageFillRole.CtrlRamNormal, weight: 1, contentRole: MemoryContentRole.CtrlRam);
        var item = new MemoryCoverageLogicalItemViewModel("mixed", [kept, write], text);
        using var host = new OutputLayoutPartsTestHost(Assert.Single(MemoryFocusLaneViewModel.Create([item], text)));
        Border[] fills = [.. host.Zoom.GetVisualDescendants().OfType<Border>()
            .Where(static border => border.Classes.Contains("memoryCoverageFill"))];
        Assert.Equal(2, fills.Length);
        Assert.Equal(host.Rail.Bounds.Width * 0.125, fills[0].Bounds.Width, precision: 3);
        Assert.Equal(fills[0].Bounds.Right, fills[1].Bounds.Left, precision: 3);
        Border hatch = Assert.IsType<Border>(fills[0].Child);
        Assert.True(hatch.IsEffectivelyVisible);
        _ = Assert.IsType<DrawingBrush>(hatch.Background);
        Assert.False(Assert.IsType<Border>(fills[1].Child).IsVisible);
        Assert.NotEqual(fills[0].Background, fills[1].Background);
    }

    /// <summary>Tiny neighbours keep subpixel physical widths and receive distinct, non-overlapping targets.</summary>
    [AvaloniaFact]
    public void TinyNeighboursRemainIndividuallyReachableWithoutDistortingTheRail()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane(tiny: true));
        Button first = host.Find<Button>("CtrlRamZoom.Tiny.0");
        Button second = host.Find<Button>("CtrlRamZoom.Tiny.1");
        Assert.True(first.IsEffectivelyVisible);
        Assert.True(second.IsEffectivelyVisible);
        Assert.False(host.Bounds(first).Intersects(host.Bounds(second)));
        Assert.InRange(host.Find<Button>("CtrlRamZoom.Slice.0").Bounds.Width, 0.01, 1);
        Assert.NotEqual(AutomationProperties.GetName(first), AutomationProperties.GetName(second));
        Assert.True(first.Focus());
        host.Press(Key.Right, PhysicalKey.ArrowRight);
        Assert.True(second.IsFocused);
        host.Press(Key.Space, PhysicalKey.Space);
        Assert.Equal(1, host.Zoom.SelectedIndex);
        Assert.Equal("0x01001–0x01001", host.Zoom.Lane!.Ranges[1].AddressRangeLabel);
    }

    /// <summary>Tiny labels stay legible on their surface before and after selection in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TinyLabelsUseSurfaceTextRatherThanFillText(bool dark)
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane(tiny: true), dark: dark);
        Button tiny = host.Find<Button>("CtrlRamZoom.Tiny.0");
        TextBlock label = Assert.IsType<TextBlock>(tiny.Content);
        Assert.True(tiny.IsEffectivelyVisible);
        Assert.Equal(label.FindResource(label.ActualThemeVariant, "NfcTextStrongBrush"), label.Foreground);
        host.Zoom.SelectedIndex = 0;
        host.Layout();
        Assert.Equal(label.FindResource(label.ActualThemeVariant, "NfcTextStrongBrush"), label.Foreground);
        Assert.Equal(1, label.Opacity);
    }

    /// <summary>One-byte writes stay visible in the detail without widening their physical targets.</summary>
    [AvaloniaFact]
    public void OneByteFillsRemainVisibleAndHiddenZoomDropsEmphasis()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane(tiny: true), width: 320);
        Button slice = host.Find<Button>("CtrlRamZoom.Slice.0");
        Border[] fills = [.. host.Zoom.GetVisualDescendants().OfType<Border>()
            .Where(static item => item.Classes.Contains("memoryCoverageFill"))];
        Assert.Equal(3, fills.Length);
        Assert.Equal(3, fills[0].Bounds.Width);
        Assert.Equal(3, fills[1].Bounds.Width);
        Assert.Equal(fills[0].Bounds.Right, fills[1].Bounds.Left);
        Assert.Equal(fills[1].Bounds.Right, fills[2].Bounds.Left);
        Assert.Equal(host.Rail.Bounds.Width, fills[2].Bounds.Right);
        host.Zoom.SelectedIndex = 0;
        host.Zoom.HoveredIndex = 1;
        host.Zoom.IsVisible = false;
        host.Layout();
        Assert.Equal(-1, host.Zoom.HoveredIndex);
        Assert.Equal(-1, host.Zoom.SelectedIndex);
        Assert.DoesNotContain("selected", slice.Classes);
    }

    /// <summary>The Master position keeps its name and range without an extra control.</summary>
    [AvaloniaFact]
    public void MasterCaptionKeepsItsNameAndRangeWithoutAnExtraTarget()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        TextBlock position = host.Find<TextBlock>("CtrlRamZoom.Position");
        Assert.Contains("Master", AutomationProperties.GetName(position), StringComparison.Ordinal);
        Assert.Contains("0x01000-0x013FF", AutomationProperties.GetName(position), StringComparison.Ordinal);
        Assert.DoesNotContain(host.Zoom.GetVisualDescendants().OfType<Border>(), static border => border.Name == "CtrlRamPositionUnderline");
        Assert.False(position.Focusable);
        Assert.Equal(-1, host.Zoom.SelectedIndex);
        Assert.Equal("NF CtrlRAM", host.Zoom.Lane!.Ranges[0].SourceLabel);
        Assert.Equal("0x100 (0.25 KiB)", host.Zoom.Lane.Ranges[0].SizeValue);
        Assert.DoesNotContain(host.Zoom.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>(), p => p.IsOpen);
    }

    /// <summary>Pointer emphasis clears on exit without changing the selected range or opening a popup.</summary>
    [AvaloniaFact]
    public void HoverHighlightsOnlyItsSliceAndLeavesSelectionIntact()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        host.Zoom.SelectedIndex = 0;
        Button normal = host.Find<Button>("CtrlRamZoom.Slice.1");
        Rect bounds = host.Bounds(normal);
        host.Window.MouseMove(new Point(bounds.Left + 3, bounds.Bottom - 3), RawInputModifiers.None);
        host.Layout();
        Assert.Equal(1, host.Zoom.HoveredIndex);
        Assert.Contains("highlighted", normal.Classes);
        Assert.Equal(0, host.Zoom.SelectedIndex);
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        host.Layout();
        Assert.Equal(-1, host.Zoom.HoveredIndex);
        Assert.DoesNotContain("highlighted", normal.Classes);
        Assert.Equal(0, host.Zoom.SelectedIndex);
    }

    /// <summary>Undefined byte ranges have no keyboard stop and do not strand arrow navigation.</summary>
    [AvaloniaFact]
    public void KeyboardSkipsPublishedUnmappedGaps()
    {
        var text = ShellTextResources.For(ShellLanguage.English);
        MemoryCoverageSegmentViewModel first = OutputLayoutPanelTestHost.Slice(0, 100, "First");
        MemoryCoverageSegmentViewModel gap = OutputLayoutPanelTestHost.Slice(100, 200, "Gap", MemoryWorkflowDisposition.Blank,
            contentRole: MemoryContentRole.Unmapped);
        MemoryCoverageSegmentViewModel last = OutputLayoutPanelTestHost.Slice(200, 300, "Last");
        using var host = new OutputLayoutPartsTestHost(new([first, gap, last], text, "Input"));
        Button firstTarget = host.Find<Button>("CtrlRamZoom.Slice.0");
        Button gapTarget = host.Find<Button>("CtrlRamZoom.Slice.1");
        Assert.True(firstTarget.Focus());
        host.Press(Key.Right, PhysicalKey.ArrowRight);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.2").IsFocused);
        Assert.False(gapTarget.Focusable);
        Assert.False(gapTarget.IsEffectivelyEnabled);
        Assert.False(host.Find<Button>("CtrlRamZoom.Tiny.1").IsEffectivelyVisible);
    }

    /// <summary>Real keyboard navigation reaches every range and leaves Escape to the host.</summary>
    [AvaloniaFact]
    public void KeyboardMovesAcrossSlicesAndSelects()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.0").Focus());
        host.Press(Key.End, PhysicalKey.End);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.2").IsFocused);
        host.Press(Key.Enter, PhysicalKey.Enter);
        Assert.Equal(2, host.Zoom.SelectedIndex);
        host.Press(Key.Home, PhysicalKey.Home);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.0").IsFocused);
        host.Press(Key.Down, PhysicalKey.ArrowDown);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.1").IsFocused);
        host.Press(Key.Space, PhysicalKey.Space);
        Assert.Equal(1, host.Zoom.SelectedIndex);
        host.Press(Key.Escape, PhysicalKey.Escape);
        Assert.Equal(1, host.Zoom.SelectedIndex);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.1").IsFocused);
    }

    /// <summary>A missing lane collapses the zoom and lets an ordinary host list take its place.</summary>
    [AvaloniaFact]
    public void MissingZoomDataLeavesTheNormalListAvailable()
    {
        using var host = new OutputLayoutPartsTestHost(null);
        Assert.False(Assert.IsType<StackPanel>(host.Zoom.Content).IsVisible);
        Assert.True(host.Fallback.IsEffectivelyVisible);
        Assert.Equal(0, host.Zoom.DesiredSize.Height);
        host.Zoom.Lane = OutputLayoutPartsTestHost.Lane();
        host.Layout();
        Assert.True(host.Zoom.IsEffectivelyVisible);
        Assert.False(host.Fallback.IsVisible);
        host.Zoom.Lane = null;
        host.Layout();
        Assert.True(host.Fallback.IsEffectivelyVisible);
        Assert.Empty(host.Rail.Children);
    }

    /// <summary>Replacing a snapshot drops old targets and hover while preserving the host selection.</summary>
    [AvaloniaFact]
    public void ReplacingDataClearsTheOldInteractionTargets()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane(tiny: true));
        host.Zoom.SelectedIndex = 1;
        host.Zoom.HoveredIndex = 0;
        Button old = host.Find<Button>("CtrlRamZoom.Tiny.1");
        host.Zoom.Lane = OutputLayoutPartsTestHost.Lane();
        host.Layout();
        Assert.Equal(1, host.Zoom.SelectedIndex);
        Assert.Equal(-1, host.Zoom.HoveredIndex);
        Assert.Null(old.GetVisualParent());
        Assert.False(host.Find<Button>("CtrlRamZoom.Tiny.1").IsEffectivelyVisible);
    }

    /// <summary>Changing the language refreshes component labels while preserving input selection and focus.</summary>
    [AvaloniaFact]
    public void LanguageChangeRelocalizesVisibleAndAccessibleComponentText()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        host.Zoom.SelectedIndex = 1;
        Button selected = host.Find<Button>("CtrlRamZoom.Slice.1");
        Assert.True(selected.Focus());
        host.Zoom.Labels = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        host.Layout();
        Assert.Contains(ShellTextResources.For(ShellLanguage.ChineseTraditional).MemoryCtrlRamDetailLabel,
            AutomationProperties.GetName(host.Find<TextBlock>("CtrlRamZoom.Position")), StringComparison.Ordinal);
        Assert.Equal(1, host.Zoom.SelectedIndex);
        Assert.True(selected.IsFocused);
    }

    /// <summary>Tab order follows physical ranges even when their visible targets move out of the rail.</summary>
    [AvaloniaFact]
    public void TabReachesTinyNeighboursInPhysicalOrder()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane(tiny: true));
        Assert.True(host.Find<Button>("CtrlRamZoom.Tiny.0").Focus());
        Assert.True(host.Find<Button>("CtrlRamZoom.Tiny.0").IsFocused);
        host.Press(Key.Tab, PhysicalKey.Tab);
        Assert.True(host.Find<Button>("CtrlRamZoom.Tiny.1").IsFocused);
        host.Press(Key.Tab, PhysicalKey.Tab);
        Assert.True(host.Find<Button>("CtrlRamZoom.Slice.2").IsFocused);
    }

    /// <summary>An empty publication supplies no lane and leaves the ordinary list visible.</summary>
    [AvaloniaFact]
    public void EmptyCoverageHasTheSameFallbackAsAnAbsentLane()
    {
        IReadOnlyList<MemoryFocusLaneViewModel> lanes = MemoryFocusLaneViewModel.Create([], ShellTextResources.For(ShellLanguage.English));
        using var host = new OutputLayoutPartsTestHost(lanes.SingleOrDefault());
        Assert.False(Assert.IsType<StackPanel>(host.Zoom.Content).IsVisible);
        Assert.True(host.Fallback.IsEffectivelyVisible);
        Assert.Empty(host.Rail.Children);
    }

    /// <summary>Clearing the input collections leaves the original physical segments on the published lane.</summary>
    [Fact]
    public void LaneRetainsItsRangesAndOriginalPhysicalParts()
    {
        MemoryFocusLaneViewModel source = OutputLayoutPartsTestHost.Lane();
        var segments = source.Ranges.ToList();
        List<MemoryCoverageLogicalItemViewModel> items = [new("lane", segments, source.Text)];
        MemoryFocusLaneViewModel lane = Assert.Single(MemoryFocusLaneViewModel.Create(items, source.Text));
        segments.Clear();
        items.Clear();
        Assert.Equal(source.Ranges, lane.Ranges.SelectMany(static range => range.Parts));
    }

    /// <summary>Resizing updates the same address geometry and preserves selection without a lift or animation.</summary>
    [AvaloniaFact]
    public void ResizeAndHoverKeepTheSelectedNameLiftedAndRangesUnchanged()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        host.Zoom.SelectedIndex = 1;
        host.Window.Width = 320;
        host.Layout();
        Button selected = host.Find<Button>("CtrlRamZoom.Slice.1");
        Rect resting = host.Bounds(selected);
        host.Zoom.HoveredIndex = 1;
        host.Layout();
        Assert.Equal(resting, host.Bounds(selected));
        Assert.Equal(1, host.Zoom.SelectedIndex);
        Assert.Equal(host.Rail.Bounds.Width * 0.5, selected.Bounds.Width, precision: 3);
        Assert.Equal(42, selected.Bounds.Height);
        Assert.Equal(-4, Canvas.GetTop(selected));
        Assert.True(selected.RenderTransform?.Value.IsIdentity ?? true, "Text keeps its original scale inside the lifted paint.");
        Assert.NotNull(selected.Transitions);
        Assert.Empty(selected.Transitions);
    }

    /// <summary>The host republishes localized lane facts instead of the control translating firmware labels.</summary>
    [AvaloniaFact]
    public void RepublishedLaneRefreshesTheLocalizedPositionAndSourceFacts()
    {
        using var host = new OutputLayoutPartsTestHost(OutputLayoutPartsTestHost.Lane());
        MemoryFocusLaneViewModel lane = OutputLayoutPartsTestHost.Lane(chinese: true);
        host.Zoom.Lane = lane;
        host.Zoom.Labels = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        host.Zoom.SelectedIndex = 1;
        host.Layout();
        Assert.Contains("主 IC", AutomationProperties.GetName(host.Find<TextBlock>("CtrlRamZoom.Position")), StringComparison.Ordinal);
        Assert.Equal(lane.Ranges[1].AccessibleDetail, AutomationProperties.GetName(host.Find<Button>("CtrlRamZoom.Slice.1")));
        Assert.Equal("合成輸入的顯示細節。", host.Zoom.Lane.Ranges[1].Detail);
    }
}
