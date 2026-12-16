// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks the clickable mapping columns at narrow widths.</summary>
public sealed class OutputLayoutPanelAlignmentTests
{
    /// <summary>Clickable mappings align their swatches and titles independently of the state and label length.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MappingColumnsRemainAlignedInBothThemes(bool dark)
    {
        using OutputLayoutPanelTestHost host = new(ColumnsModel(), width: 480, dark: dark);
        Grid first = Assert.IsType<Grid>(host.Find<Button>("OutputLayout.Row.0").Content);
        for (int i = 0; i < 12; i++)
        {
            Border mapping = host.Mapping(i);
            Grid grid = Assert.IsType<Grid>(host.Find<Button>($"OutputLayout.Row.{i}").Content);
            Near(3, host.Bounds(grid.Children[0]).Width);
            Near(host.Bounds(first.Children[0]).Left, host.Bounds(grid.Children[0]).Left);
            Near(host.Bounds(first.Children[1]).Left, host.Bounds(grid.Children[1]).Left);
            Assert.True(host.Bounds(grid.Children[1]).Right <= host.Bounds(grid.Children[2]).Left);
            Assert.True(mapping.IsHitTestVisible);
            _ = Assert.Single(mapping.GetVisualDescendants().OfType<Button>());
        }
    }

    /// <summary>Applies the same half-pixel tolerance to every measured anchor.</summary>
    internal static void Near(double expected, double actual)
    {
        Assert.InRange(Math.Abs(expected - actual), 0, 0.5);
    }

    private static OutputLayoutPanelModel ColumnsModel()
    {
        return new(Enumerable.Range(0, 12).Select(index => OutputLayoutPanelTestHost.Slice(index * 100, (index + 1) * 100,
            $"Region {index}", index == 11 ? MemoryWorkflowDisposition.Kept : MemoryWorkflowDisposition.WillWrite,
            contentRole: index == 11 ? MemoryContentRole.CtrlRam : MemoryContentRole.General)));
    }
}
