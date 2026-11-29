using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Grouped panel rows retain every original slice and exact address geometry at all widths.</summary>
public sealed class OutputLayoutPanelGeometryTests
{
    /// <summary>Replacing one display snapshot builds every physical block once without per-segment rebuilds.</summary>
    [AvaloniaFact]
    public void OnePublicationBuildsEachPhysicalBlockExactlyOnce()
    {
        using OutputLayoutPanelTestHost host = new();
        int addedBlocks = 0;
        host.Bar.Children.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Add)
            {
                addedBlocks += change.NewItems!.Count;
            }
        };

        MemoryCoverageSegmentViewModel[] slices = MemoryCoverageBarProjectionTests.Example();
        host.Panel.Model = new(slices);
        host.Layout();
        Assert.Equal(slices.Length, addedBlocks);
        Assert.Equal(slices, host.Bar.Children.Select(static block => Assert.IsType<MemoryCoverageSegmentViewModel>(block.DataContext)));
    }

    /// <summary>Tiny grouping never inflates physical blocks or introduces gaps between adjacent ranges.</summary>
    [AvaloniaTheory]
    [InlineData(240, false)]
    [InlineData(388, false)]
    [InlineData(620, false)]
    [InlineData(240, true)]
    [InlineData(388, true)]
    [InlineData(620, true)]
    public void GroupedRowsRetainExactProportionalBounds(int width, bool dark)
    {
        MemoryCoverageSegmentViewModel[] slices = MemoryCoverageBarProjectionTests.Example();
        OutputLayoutPanelModel model = new(slices);
        using OutputLayoutPanelTestHost host = new(model, width: width + 92, dark: dark);
        Assert.Equal(3, model.Rows.Count);
        OutputLayoutPanelRow group = model.Rows[1];
        Assert.Equal(8, group.Members.Count);
        Assert.Equal(slices, model.Rows.SelectMany(static row => row.Members));
        for (int index = 0; index < group.Members.Count; index++)
        {
            Assert.Same(slices[index + 1], group.Members[index]);
        }

        Canvas bar = host.Bar;
        Assert.Equal(slices.Length, bar.Children.Count);
        Assert.InRange(Math.Abs(bar.Bounds.Width - width), 0, 1);
        Assert.Equal(34, bar.Bounds.Height);
        Assert.Equal(0, bar.Children[0].Bounds.Left);
        Assert.InRange(Math.Abs(bar.Children[^1].Bounds.Right - width), 0, 1);
        Assert.InRange(Math.Abs(bar.Children[1].Bounds.Left - (width * 0.4921875)), 0, 1);
        double groupWidth = bar.Children[8].Bounds.Right - bar.Children[1].Bounds.Left;
        Assert.InRange(Math.Abs(groupWidth - (width / 32d)), 0, 1);
        for (int index = 0; index < slices.Length; index++)
        {
            Assert.Same(slices[index], bar.Children[index].DataContext);
            double expectedWidth = width * (slices[index].RangeEndExclusive!.Value - slices[index].RangeStart!.Value) / (double)0x80000;
            Assert.True(Math.Abs(bar.Children[index].Bounds.Width - expectedWidth) <= 1,
                $"slice {index}: width {bar.Children[index].Bounds.Width}, left {bar.Children[index].Bounds.Left}, expected {expectedWidth}, bar {bar.Bounds.Width}");
            if (index > 0)
            {
                Assert.InRange(Math.Abs(bar.Children[index].Bounds.Left - bar.Children[index - 1].Bounds.Right), 0, 1);
            }
        }

        Rect[] resting = [.. bar.Children.Select(static child => child.Bounds)];
        host.Click(host.Row(group.PinLabel));
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row(group.PinLabel)).IsVisible);
        Assert.True(host.Row(group.PinLabel).IsFocused);
        Assert.Equal(resting, bar.Children.Select(static child => child.Bounds).ToArray());

        Border local = Assert.Single(OutputLayoutPanelTestHost.Body(host.Row(group.PinLabel))
            .GetVisualDescendants().OfType<Border>(), static border => border.Classes.Contains("outputLayoutLocalBar"));
        Canvas strip = Assert.IsType<Canvas>(local.Child);
        Assert.Equal(8, strip.Children.Count);
        Assert.Equal(0, strip.Children[0].Bounds.Left);
        Assert.InRange(Math.Abs(strip.Children[^1].Bounds.Right - strip.Bounds.Width), 0, 1);
        for (int index = 0; index < strip.Children.Count; index++)
        {
            Border fill = Assert.IsType<Border>(strip.Children[index]);
            Assert.Equal(default, fill.BorderThickness);
            Assert.InRange(Math.Abs(fill.Bounds.Width - (strip.Bounds.Width * group.Members[index].BarWidth / 0x4000)), 0, 1);
            if (index > 0)
            {
                Assert.InRange(Math.Abs(fill.Bounds.Left - strip.Children[index - 1].Bounds.Right), 0, 1);
            }
        }
    }
}
