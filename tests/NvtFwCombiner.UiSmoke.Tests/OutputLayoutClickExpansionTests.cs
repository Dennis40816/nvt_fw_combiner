// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Click paths, v11 selection and real page viewport regressions.</summary>
public sealed class OutputLayoutClickExpansionTests
{
    /// <summary>Rows and bars toggle the same path without automatically selecting a child.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RowAndBarShareOnePathAndOnlyTheInnermostItemLifts(bool dark)
    {
        MemoryCoverageSegmentViewModel first = OutputLayoutPanelTestHost.Slice(0, 100, "First leaf", slot: "first");
        MemoryCoverageSegmentViewModel second = OutputLayoutPanelTestHost.Slice(100, 200, "Second leaf", slot: "second");
        using var host = new OutputLayoutPanelTestHost(new([OutputLayoutPanelTestHost.Parent(first, second)]), dark: dark);
        Button parent = host.Find<Button>("OutputLayout.Row.0");
        host.Click(parent);
        Assert.True(host.Inline.IsVisible);
        Assert.Contains("inner", host.Mapping(0).Classes);
        CtrlRamZoomBar bar = Assert.Single(host.Inline.GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.Equal(-1, bar.SelectedIndex);
        Button row = host.Find<Button>("OutputLayout.Child.0");
        IExpandCollapseProvider provider = ControlAutomationPeer.CreatePeerForElement(row).GetProvider<IExpandCollapseProvider>()!;
        Assert.Equal(ExpandCollapseState.Collapsed, provider.ExpandCollapseState);
        host.Click(row);
        Assert.True(row.IsFocused);
        Assert.Equal(0, bar.SelectedIndex);
        Assert.Equal(ExpandCollapseState.Expanded, provider.ExpandCollapseState);
        Assert.DoesNotContain("inner", host.Mapping(0).Classes);
        Border selected = row.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("outputLayoutRow"));
        Assert.Contains("inner", selected.Classes);
        Assert.Contains(host.Inline.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == first.SourceLabel);
        host.Window.MouseMove(host.Bounds(host.Find<Button>("CtrlRamZoom.Slice.1")).Center, RawInputModifiers.None);
        host.Layout();
        Assert.Equal(0, bar.SelectedIndex);
        host.Click(host.Find<Button>("CtrlRamZoom.Slice.0"));
        Assert.Equal(-1, bar.SelectedIndex);
        Assert.Equal(ExpandCollapseState.Collapsed, provider.ExpandCollapseState);
        Assert.Contains("inner", host.Mapping(0).Classes);
        host.Click(host.Bar.Children[0]);
        Assert.False(host.Inline.IsVisible);
    }

    /// <summary>Selected paint fits its name; ordinary siblings are masked and error participants remain visible.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NamesStayAboveMasksAndErrorsAreExempt(bool dark)
    {
        MemoryCoverageSegmentViewModel tiny = OutputLayoutPanelTestHost.Slice(0, 1, "A small named region", slot: "tiny");
        MemoryCoverageSegmentViewModel conflict = OutputLayoutPanelTestHost.Slice(500, 600, "Conflict", role: MemoryCoverageFillRole.Conflict,
            severity: MemoryDiagnosticSeverity.Error);
        using var host = new OutputLayoutPanelTestHost(new([tiny,
            OutputLayoutPanelTestHost.Slice(1, 1000, "Large region", slot: "large"), conflict,
            OutputLayoutPanelTestHost.Slice(1000, 1100, "Ordinary sibling", slot: "ordinary")]), width: 620, dark: dark);
        Button row = host.Find<Button>("OutputLayout.Row.0");
        TextBlock title = row.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == tiny.DisplayTitle);
        double restingLeft = host.Bounds(title).Left;
        host.Click(row);
        Assert.Equal(restingLeft, host.Bounds(title).Left, 2);
        Border block = Assert.IsType<Border>(host.Bar.Children[0]);
        TextBlock label = block.GetVisualDescendants().OfType<TextBlock>().Single();
        label.Measure(Size.Infinity);
        Assert.True(block.Bounds.Width >= label.DesiredSize.Width + 18);
        Assert.Equal(42, block.Bounds.Height);
        Assert.False(Mask(host.Bar.Children[1]).IsVisible); // This range intersects the published conflict.
        Assert.False(Mask(host.Mapping(1)).IsVisible);
        Assert.False(Mask(host.Bar.Children[2]).IsVisible);
        Assert.True(Mask(host.Bar.Children[3]).IsVisible);
        Assert.True(Mask(host.Mapping(3)).IsVisible);
        TextBlock maskedName = host.Bar.Children[3].GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.Equal(0.72, maskedName.Opacity);
        Assert.Equal(maskedName.FindResource(maskedName.ActualThemeVariant, "NfcTextStrongBrush"), maskedName.Foreground);
        Border marker = row.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("outputLayoutMarker"));
        Assert.Equal(3, marker.Bounds.Width);
        Assert.Equal(34, marker.Bounds.Height);
        Assert.True(host.Bounds(marker).Top > host.Bounds(row).Top);
        Assert.True(host.Bounds(marker).Bottom < host.Bounds(row).Bottom);
        Grid fact = host.Inline.GetVisualDescendants().OfType<Grid>().First(grid => grid.Children.OfType<TextBlock>().Any(text => text.Text == ShellTextResources.For(ShellLanguage.English).MemoryTargetAddressLabel));
        Assert.Equal(host.Bounds(title).Left, host.Bounds(fact).Left, 2);
    }

    /// <summary>Unmapped uses only its typed classification; a named reserved region stays inspectable.</summary>
    [AvaloniaFact]
    public void OnlyPublishedUnmappedRegionsAreHatchedAndExcludedFromRows()
    {
        MemoryCoverageSegmentViewModel gap = OutputLayoutPanelTestHost.Slice(0, 100, "Opaque name", MemoryWorkflowDisposition.Blank,
            contentRole: MemoryContentRole.Unmapped);
        MemoryCoverageSegmentViewModel reserved = OutputLayoutPanelTestHost.Slice(100, 200, "Reserved", MemoryWorkflowDisposition.Kept,
            contentRole: MemoryContentRole.Reserved);
        using var host = new OutputLayoutPanelTestHost(new([gap, reserved]));
        _ = Assert.Single(host.Panel.Model!.Rows);
        Assert.Same(reserved, host.Panel.Model.Rows[0].Primary);
        Assert.False(host.Bar.Children[0].IsHitTestVisible);
        Assert.Contains(host.Bar.Children[0].GetVisualDescendants().OfType<Border>(), border => border.Background is DrawingBrush);
        host.Click(host.Find<Button>("OutputLayout.Row.0"));
        Assert.True(host.Inline.IsVisible);
        Assert.Contains(host.Inline.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == reserved.SourceLabel);
    }

    /// <summary>A redraw preserves the exact child disclosure focus and its open path.</summary>
    [AvaloniaFact]
    public void ChildFocusAndPathSurviveLocalizedRedraw()
    {
        MemoryCoverageSegmentViewModel parent = OutputLayoutPanelTestHost.Parent(
            OutputLayoutPanelTestHost.Slice(0, 100, "First", slot: "first"),
            OutputLayoutPanelTestHost.Slice(100, 200, "Second", slot: "second"));
        using var host = new OutputLayoutPanelTestHost(new([parent]));
        host.Click(host.Find<Button>("OutputLayout.Row.0"));
        host.Click(host.Find<Button>("OutputLayout.Child.1"));
        host.Panel.Labels = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        host.Layout();
        Button restored = host.Find<Button>("OutputLayout.Child.1");
        Assert.True(restored.IsFocused);
        Assert.Equal(ExpandCollapseState.Expanded,
            ControlAutomationPeer.CreatePeerForElement(restored).GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState);
        Assert.Contains(host.Inline.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "位元組");
    }

    /// <summary>Both actual page scroll owners reveal a row and the first opened content above the action rail.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RealPageScrollRevealsTheFirstContentForRowAndBar(bool replace, bool viaBar)
    {
        using var workspace = TempWorkspace.Create("layout-click-scroll");
        if (replace)
        {
            await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, height: 700);
            await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(host.Shell, TestContext.Current.CancellationToken);
            await host.SettleAsync();
            AssertViewport(host.Window, host.Panel, viaBar);
        }
        else
        {
            await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, height: 700);
            await host.LoadStandardAsync();
            AssertViewport(host.Window, host.Panel, viaBar);
        }
    }

    private static void AssertViewport(Window window, OutputLayoutPanel panel, bool viaBar)
    {
        ScrollViewer scroll = panel.GetVisualAncestors().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        window.UpdateLayout();
        Button row = panel.GetVisualDescendants().OfType<Button>().Last(button => button.Classes.Contains("outputLayoutMappingButton") && button.IsEffectivelyVisible);
        if (viaBar)
        {
            OutputLayoutPanelRow model = (OutputLayoutPanelRow)row.DataContext!;
            Control block = panel.FindControl<Canvas>("LayoutRowTargets")!.Children
                .Concat(panel.FindControl<Canvas>("LayoutBar")!.Children).First(control =>
                    control.DataContext is MemoryCoverageSegmentViewModel segment && model.Contains(segment));
            using Pointer pointer = new(1, PointerType.Mouse, true);
            block.RaiseEvent(new PointerPressedEventArgs(block, pointer, window,
                default, 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        }
        else { row.Command!.Execute(null); }
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Border inline = panel.FindControl<Border>("LayoutInline")!;
        Assert.True(inline.IsEffectivelyVisible);
        Control first = inline.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsEffectivelyVisible && button.Classes.Contains("outputLayoutMappingButton"))
            ?? (Control)inline.GetVisualDescendants().OfType<Grid>().First(grid => grid.IsEffectivelyVisible && grid.Children.OfType<TextBlock>().Any());
        double top = row.TranslatePoint(default, scroll)!.Value.Y;
        double bottom = first.TranslatePoint(new Point(0, first.Bounds.Height), scroll)!.Value.Y;
        double available = scroll.Viewport.Height;
        if (window.FindControl<StackPanel>("CompositionBuildActionRail") is { IsVisible: true } rail)
        {
            available = Math.Min(available, rail.TranslatePoint(default, scroll)!.Value.Y);
        }
        Assert.InRange(top, -0.5, available);
        Assert.InRange(bottom, 0, available + 0.5);
    }

    private static Border Mask(Control control)
    {
        return control.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("outputLayoutMask"));
    }
}
