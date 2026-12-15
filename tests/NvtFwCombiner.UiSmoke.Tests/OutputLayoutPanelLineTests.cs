using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Each band keeps a visible line and a separately reachable label at dense positions.</summary>
public sealed class OutputLayoutPanelLineTests
{
    /// <summary>Labels avoid their neighbours without moving the physical spans.</summary>
    [AvaloniaTheory]
    [InlineData(420, true)]
    [InlineData(960, false)]
    public void DenseLabelsKeepTheirOwnRangeAndConnector(int width, bool dark)
    {
        using var host = new OutputLayoutPanelTestHost(new(Enumerable.Range(0, 12).Select(i =>
            OutputLayoutPanelTestHost.Slice(i, i + 1, $"Block {i}", slot: $"slot{i}"))
            .Append(OutputLayoutPanelTestHost.Slice(12, 1000, "Tail"))), width, dark);
        Canvas rail = host.Panel.FindControl<Canvas>("LayoutLines")!;
        Button[] labels = host.Lines;
        Assert.Equal(13, labels.Length);
        Border[] hits = [.. rail.Children.OfType<Border>().Where(static hit => hit.Child is Border)];
        Assert.Equal(labels.Length, hits.Length);
        for (int i = 0; i < labels.Length; i++)
        {
            Button label = labels[i];
            Assert.True(label.Focusable);
            Assert.InRange(host.Bounds(label).Left, host.Bounds(rail).Left - 0.5, host.Bounds(rail).Right);
            Assert.True(host.Bounds(label).Right <= host.Bounds(rail).Right + 0.5);
            if (i > 0 && label.Bounds.Y == labels[i - 1].Bounds.Y)
            {
                Assert.True(label.Bounds.Left - labels[i - 1].Bounds.Right >= 6);
            }
            Border line = Assert.IsType<Border>(hits[i].Child);
            Assert.Equal(2, line.Bounds.Height);
            Assert.Equal(1, line.Opacity);
            Assert.True(hits[i].Bounds.Height > line.Bounds.Height);
            OutputLayoutPanelAlignmentTests.Near(rail.Bounds.Width * i / 1000, Canvas.GetLeft(hits[i]));
        }
        Assert.True(labels[4].Focus());
        host.Key(Key.Enter, PhysicalKey.Enter);
        Border connector = Assert.Single(rail.Children.OfType<Border>(), static item => item.IsVisible && item.Child is null);
        OutputLayoutPanelAlignmentTests.Near(labels[4].Bounds.Center.X, connector.Bounds.Center.X);
        Assert.True(host.Bounds(host.Inline).Top >= host.Bounds(rail).Bottom);
        Assert.Contains("active", host.Mapping(4).Classes);
    }
}
