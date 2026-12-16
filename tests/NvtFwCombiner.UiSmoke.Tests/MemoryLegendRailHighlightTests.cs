using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Every rail slice of a loaded image lights its own row when expanded by click.</summary>
public sealed class MemoryLegendRailHighlightTests
{
    /// <summary>Each AB line lights its mapping without opening a popup.</summary>
    [AvaloniaTheory]
    [InlineData("NT51929", "nt51929-ab-t05-d06")]
    [InlineData("NT51950", "nt51950-ab-boe-d82t80")]
    public async Task ClickingEveryAbLineLightsItsMapping(string ic, string caseId)
    {
        using var workspace = TempWorkspace.Create("legend-rail-highlight");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync(ic, caseId);
        Canvas bar = host.Panel.FindControl<Canvas>("LayoutBar")!;
        Assert.NotEmpty(bar.Children);
        foreach (Control slice in bar.Children)
        {
            MemoryCoverageSegmentViewModel segment = Assert.IsType<MemoryCoverageSegmentViewModel>(slice.DataContext);
            Button line = host.LineFor(segment);
            Border highlight = OutputLayoutPanelTestHost.MappingFor(host.Panel, segment);
            line.BringIntoView();
            host.Render();
            host.Window.MouseMove(host.Bounds(line).Center, RawInputModifiers.None);
            Assert.False(host.Inline.IsVisible);
            host.Window.MouseDown(host.Bounds(line).Center, MouseButton.Left);
            host.Window.MouseUp(host.Bounds(line).Center, MouseButton.Left);
            host.Render();
            Assert.Contains("active", highlight.Classes);
            _ = Assert.Single(host.Panel.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("outputLayoutRow") && border.Classes.Contains("active"));
            Assert.Contains("active", line.Classes);
            Assert.True(host.Inline.IsVisible);
            line.BringIntoView();
            host.Render();
            host.Window.MouseDown(host.Bounds(line).Center, MouseButton.Left);
            host.Window.MouseUp(host.Bounds(line).Center, MouseButton.Left);
            host.Render();
            Assert.DoesNotContain("active", highlight.Classes);
            Assert.DoesNotContain("active", line.Classes);
            Assert.False(host.Inline.IsVisible);
        }
        Assert.DoesNotContain(host.Window.GetVisualDescendants(), static control => control.Name is "MemoryLocalView" or "MemorySliceCard");
    }

    /// <summary>A CtrlRAM lane highlights its current member while preserving its physical lane facts.</summary>
    [AvaloniaFact]
    public async Task ClickingACtrlRamLaneLightsItsContainingSectionRow()
    {
        using var workspace = TempWorkspace.Create("legend-lane-highlight");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace,
            width: 1440, height: 2400);
        await host.LoadCtrlRamAsync();
        MemoryCoverageSegmentViewModel selected = host.Model.RowSegments.First(
            static segment => segment.CtrlRamRegionRole == CtrlRamRegionRole.Nf && segment.IsSelectedForWrite);
        Button line = host.LineFor(selected);
        Border mapping = OutputLayoutPanelTestHost.MappingFor(host.Panel, selected);
        line.BringIntoView();
        host.Render();
        host.Window.MouseMove(host.Bounds(line).Center, RawInputModifiers.None);
        Assert.False(host.Inline.IsVisible);
        host.Window.MouseDown(host.Bounds(line).Center, MouseButton.Left);
        host.Window.MouseUp(host.Bounds(line).Center, MouseButton.Left);
        host.Render();
        Button target = mapping.GetVisualDescendants().OfType<Button>()
            .First(static button => button.Classes.Contains("outputLayoutMappingButton"));
        target.BringIntoView();
        host.Render();
        host.Window.MouseMove(host.Bounds(target).Center, RawInputModifiers.None);
        host.Render();
        Assert.True(target.IsPointerOver);
        Assert.Contains("active", line.Classes);
        Assert.Contains("active", mapping.Classes);
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        Assert.False(target.IsPointerOver);
        host.Render();
        Assert.Contains("active", line.Classes);
        Assert.Contains("active", mapping.Classes);
        Assert.True(host.Inline.IsVisible);
        host.Window.MouseDown(host.Bounds(target).Center, MouseButton.Left);
        host.Window.MouseUp(host.Bounds(target).Center, MouseButton.Left);
        host.Render();
        Assert.DoesNotContain("active", line.Classes);
        Assert.DoesNotContain("active", mapping.Classes);
        Assert.False(host.Inline.IsVisible);
        host.AssertDetails(selected);
        Assert.DoesNotContain(host.Window.GetVisualDescendants(),
            static control => control.Name is "MemoryLocalView" or "MemorySliceCard");
    }

}
