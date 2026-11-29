// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using Path = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Protects the owner's common column grid, padded pins and vertically centred disclosures.</summary>
public sealed class OutputLayoutPanelAlignmentTests
{
    /// <summary>Containing overview ranges cannot reverse detail marker numbers on the bar.</summary>
    [AvaloniaFact]
    public void NestedListedRangesKeepPinNumbersIncreasingFromLeftToRight()
    {
        MemoryCoverageSegmentViewModel overview = OutputLayoutPanelTestHost.Slice(0, 1000, "Overview", MemoryWorkflowDisposition.Resolved);
        MemoryCoverageSegmentViewModel first = OutputLayoutPanelTestHost.Slice(0, 200, "First");
        MemoryCoverageSegmentViewModel second = OutputLayoutPanelTestHost.Slice(200, 400, "Second");
        using OutputLayoutPanelTestHost host = new(new([overview, first, second]));
        Assert.Equal([first, second, overview], host.Panel.Model!.Rows.SelectMany(static row => row.Members));
        Assert.Equal(["OutputLayout.Pin.1", "OutputLayout.Pin.2", "OutputLayout.Pin.3"],
            host.Pins.Children.OrderBy(pin => host.Bounds(pin).Left).Select(AutomationProperties.GetAutomationId));
    }

    /// <summary>Single and double digit pins share the group swatch and title anchors in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeadersAndRowsShareSwatchAndTitleColumnsRegardlessOfPinWidth(bool dark)
    {
        using OutputLayoutPanelTestHost host = new(ColumnsModel(), dark: dark);
        host.Click(host.Group(OutputLayoutGroupKind.Kept));
        Grid write = GroupGrid(host.Group(OutputLayoutGroupKind.Write));
        Rect swatch = host.Bounds(write.Children[0]);
        Rect title = host.Bounds(write.Children[1]);
        Assert.All(host.Panel.Model!.Rows, row =>
        {
            Grid grid = RowGrid(host.Row(row.PinLabel));
            Near(10, host.Bounds(grid.Children[1]).Width);
            Near(swatch.Left, host.Bounds(grid.Children[1]).Left);
            Near(title.Left, host.Bounds(grid.Children[2]).Left);
        });
        Grid kept = GroupGrid(host.Group(OutputLayoutGroupKind.Kept));
        Near(10, swatch.Width);
        Near(10, host.Bounds(kept.Children[0]).Width);
        Near(swatch.Left, host.Bounds(kept.Children[0]).Left);
        Near(title.Left, host.Bounds(kept.Children[1]).Left);
        Border narrow = Assert.IsType<Border>(RowGrid(host.Row("1")).Children[0]);
        Border wide = Assert.IsType<Border>(RowGrid(host.Row("12")).Children[0]);
        Assert.True(host.Bounds(wide).Width > host.Bounds(narrow).Width);
        Assert.True(host.Row("12").Focus(NavigationMethod.Tab));
        host.Layout();
        Near(swatch.Left, host.Bounds(RowGrid(host.Row("12")).Children[1]).Left);
        Near(title.Left, host.Bounds(RowGrid(host.Row("12")).Children[2]).Left);
    }

    /// <summary>A left-clamped range marker and two digit row markers keep text inside their padded outlines.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasuredPinsContainRangeAndDoubleDigitLabelsWithoutCollisions(bool dark)
    {
        MemoryCoverageSegmentViewModel[] ranges = [.. Enumerable.Range(0, 12).Select(index =>
            OutputLayoutPanelTestHost.Slice(index < 6 ? index : 6 + ((index - 6) * 1000),
                index < 6 ? index + 1 : 6 + ((index - 5) * 1000), $"Block {index}", slot: $"slot-{index}"))];
        using OutputLayoutPanelTestHost host = new(new(ranges), dark: dark);
        Border first = Assert.IsType<Border>(host.Pins.Children[0]);
        Assert.Equal("1–6", Assert.IsType<TextBlock>(first.Child).Text);
        Near(host.Bounds(host.Pins).Left, host.Bounds(first).Left);
        AssertPinPadding(host.Bounds, first);
        AssertPinPadding(host.Bounds, Assert.IsType<Border>(RowGrid(host.Row("12")).Children[0]));
        Assert.All(host.Panel.GetVisualDescendants().OfType<Border>()
            .Where(static border => border.IsEffectivelyVisible && border.Classes.Contains("outputLayoutPin")),
            pin => AssertPinPadding(host.Bounds, pin));
        Control[] pins = [.. host.Pins.Children.OrderBy(pin => host.Bounds(pin).Left)];
        for (int index = 0; index < pins.Length; index++)
        {
            Assert.True(host.Bounds(pins[index]).Left >= host.Bounds(host.Pins).Left - 0.5);
            Assert.True(host.Bounds(pins[index]).Right <= host.Bounds(host.Pins).Right + 0.5);
            if (index > 0) { Assert.True(host.Bounds(pins[index - 1]).Right <= host.Bounds(pins[index]).Left + 0.5); }
        }
        Assert.Equal(Enumerable.Range(1, 12), pins.SelectMany(static pin => (OutputLayoutPanelRow[])pin.DataContext!)
            .SelectMany(static row => Enumerable.Range(row.FirstPin, row.Members.Count)));
    }

    /// <summary>Wrapped titles, Warning and Partial badges, groups and technical disclosures centre their chevrons.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChevronsAndExceptionBadgesAreCentredOnEveryDisclosure(bool dark)
    {
        MemoryCoverageSegmentViewModel[] ranges =
        [
            OutputLayoutPanelTestHost.Slice(0, 100, new string('W', 90), severity: MemoryDiagnosticSeverity.Warning),
            OutputLayoutPanelTestHost.Slice(100, 200, "Mixed", MemoryWorkflowDisposition.WillReplace, artifact: "mixed"),
            OutputLayoutPanelTestHost.Slice(200, 300, "Mixed", MemoryWorkflowDisposition.Kept, artifact: "mixed"),
        ];
        using OutputLayoutPanelTestHost host = new(new(ranges), width: 430, dark: dark);
        host.Click(host.Row("1"));
        host.Click(host.Technical("1"));
        Assert.True(host.Technical("1").Focus(NavigationMethod.Tab));
        host.Layout();
        Button[] headers = [.. host.Panel.GetVisualDescendants().OfType<Button>()
            .Where(static button => button.IsEffectivelyVisible && button.Classes.Contains("hexChangedBlockRow"))];
        Assert.Contains(headers, static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Technical");
        Assert.All(headers, header => AssertCentred(host.Bounds, header));
        Assert.Equal(["Warning", "Partial"], host.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible && text.Classes.Contains("outputLayoutBadge")).Select(static text => text.Text));
    }

    /// <summary>Returns the row's marker, swatch, title and badge grid.</summary>
    internal static Grid RowGrid(Button row)
    {
        Grid frame = Assert.IsType<Grid>(row.Content);
        return Assert.IsType<Grid>(Assert.IsType<Border>(frame.Children[0]).Child);
    }

    /// <summary>Returns the group header grid, which precedes the disclosure chevron.</summary>
    internal static Grid GroupGrid(Button group)
    {
        return Assert.IsType<Grid>(Assert.IsType<Grid>(group.Content).Children[0]);
    }

    /// <summary>Compares window-coordinate centres with the owner's half-pixel tolerance.</summary>
    internal static void AssertCentred(Func<Control, Rect> bounds, Button header)
    {
        Path chevron = Assert.Single(header.GetVisualDescendants().OfType<Path>());
        Near(bounds(header).Center.Y, bounds(chevron).Center.Y);
        Assert.All(header.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible && text.Classes.Contains("outputLayoutBadge")),
            badge => Near(bounds(chevron).Center.Y, bounds(badge).Center.Y));
    }

    /// <summary>Applies the same half-pixel tolerance to every measured anchor.</summary>
    internal static void Near(double expected, double actual)
    {
        Assert.InRange(Math.Abs(expected - actual), 0, 0.5);
    }

    /// <summary>Checks the transformed label against the inside edge of its padded outline.</summary>
    private static void AssertPinPadding(Func<Control, Rect> bounds, Border pin)
    {
        TextBlock text = Assert.IsType<TextBlock>(pin.Child);
        Rect frame = bounds(pin);
        Rect label = bounds(text);
        Assert.True(label.Left >= frame.Left + pin.BorderThickness.Left + 4 - 0.5);
        Assert.True(label.Right <= frame.Right - pin.BorderThickness.Right - 4 + 0.5);
        Assert.True(label.Top >= frame.Top + pin.BorderThickness.Top - 0.5);
        Assert.True(label.Bottom <= frame.Bottom - pin.BorderThickness.Bottom + 0.5);
    }

    /// <summary>Includes both marker widths and a kept group without artifact coalescing.</summary>
    private static OutputLayoutPanelModel ColumnsModel()
    {
        return new(Enumerable.Range(0, 12).Select(index => OutputLayoutPanelTestHost.Slice(index * 100, (index + 1) * 100,
            $"Region {index}", index == 11 ? MemoryWorkflowDisposition.Kept : MemoryWorkflowDisposition.WillWrite,
            contentRole: index == 11 ? MemoryContentRole.CtrlRam : MemoryContentRole.General)));
    }
}
