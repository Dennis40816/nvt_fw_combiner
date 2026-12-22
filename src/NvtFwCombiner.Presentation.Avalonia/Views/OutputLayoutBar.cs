using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Markup.Xaml.Styling;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>One proportional bar for one list of display nodes, independent of physical discontinuities.</summary>
internal sealed class OutputLayoutBar : Panel
{
    private readonly List<(Button Button, TextBlock Label, bool Selected)> _segments = [];
    private readonly double _height;
    // The selected segment is lifted by this vertical scale, so its ring, corners and shadow grow with it.
    private const double Lift = 1.24;

    internal OutputLayoutBar(IReadOnlyList<OutputLayoutNodeViewModel> nodes, int selectedIndex,
        string indexPath, Action<int> toggle, IReadOnlyList<OutputLayoutDisplayRange> issues)
    {
        Nodes = nodes;
        _height = indexPath.Length == 0 ? 36 : 28;
        ClipToBounds = false;
        // The lifted segment and its shadow draw over the rows and the open card below the bar.
        ZIndex = selectedIndex >= 0 ? 2 : 0;
        Classes.Add("layoutNodeBar");
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://NvtFwCombiner.Presentation.Avalonia/"))
        { Source = new Uri("avares://NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml") });
        for (int i = 0; i < nodes.Count; i++)
        {
            int index = i;
            OutputLayoutNodeViewModel node = nodes[i];
            bool selected = i == selectedIndex;
            var label = new TextBlock
            {
                Text = node.IsHatched ? string.Empty : node.DisplayName,
                Classes = { "layoutNodeBarLabel" },
                TextTrimming = TextTrimming.None,
                // Rounding the centred position moves the text up to a pixel to the left.
                UseLayoutRounding = false,
                RenderTransform = selected ? new ScaleTransform(1, 1 / Lift) : null,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var mask = new Border { Classes = { "layoutNodeMask" }, IsHitTestVisible = false };
            OutputLayoutVisuals.Resource(mask, Border.BackgroundProperty, "NfcMemoryPanelSurfaceBrush");
            var content = new Border
            {
                // The lifted segment's fill rounds itself: a clip on the same edge would antialias it twice.
                ClipToBounds = !selected || issues.Count > 0,
                CornerRadius = selected ? new CornerRadius(7) : nodes.Count == 1 ? new CornerRadius(6) :
                    i == 0 ? new CornerRadius(6, 0, 0, 6) : i == nodes.Count - 1 ? new CornerRadius(0, 6, 6, 0) : default,
                BorderThickness = new Thickness(0, 0, !selected && i < nodes.Count - 1 ? 1 : 0, 0),
                Child = new Panel { Children = { Paint(node, selected ? new CornerRadius(7) : default), mask, label, new RangeMarkers(node, issues) } },
            };
            OutputLayoutVisuals.Resource(content, Border.BorderBrushProperty, "NfcMemoryPanelSurfaceBrush");
            var button = new Button
            {
                Classes = { "layoutNodeSegment" },
                Content = content,
                Background = Brushes.Transparent,
                DataContext = node,
                Focusable = !node.IsHatched,
                IsHitTestVisible = !node.IsHatched,
                CornerRadius = content.CornerRadius,
                ZIndex = selected ? 2 : 0,
                RenderTransform = selected ? new ScaleTransform(1, Lift) : null,
            };
            bool dimmed = selectedIndex >= 0 && !selected && !node.HasProblem;
            // A solid segment dims its own fill; only the hatch needs a mask on top.
            mask.IsVisible = dimmed && node.IsHatched;
            if (dimmed) { OutputLayoutVisuals.Resource(label, TextBlock.ForegroundProperty, "NfcTextStrongBrush"); }
            button.Classes.Set("selected", selected);
            button.Classes.Set("problem", node.HasProblem);
            button.Classes.Set("dimmed", dimmed);
            button.Classes.Set("solid", !node.IsHatched);
            OutputLayoutVisuals.Name(button, node.AccessibleName, $"OutputLayout.Segment.{indexPath}{i}");
            if (!node.IsHatched) { button.Click += (_, _) => toggle(index); }
            Children.Add(button);
            _segments.Add((button, label, selected));
        }
    }

    internal IReadOnlyList<OutputLayoutNodeViewModel> Nodes { get; }

    internal static Control Paint(OutputLayoutNodeViewModel node, CornerRadius corners = default)
    {
        var fill = new Border { Classes = { "layoutNodePaint" }, CornerRadius = corners };
        OutputLayoutVisuals.Resource(fill, Border.BackgroundProperty,
            node.IsHatched ? "NfcMemoryTrackBrush" : node.FillBrushKey);
        var panel = new Panel { Children = { fill } };
        if (node.IsHatched)
        {
            var hatch = new Border();
            OutputLayoutVisuals.Resource(hatch, Border.BackgroundProperty, "NfcKeptStripeBrush");
            OutputLayoutVisuals.Resource(hatch, Visual.OpacityMaskProperty, "LayoutUnnamedHatchMask");
            panel.Children.Add(hatch);
        }
        else if (node.ShadeOpacity > 0)
        {
            var shade = new Border { Opacity = node.ShadeOpacity, CornerRadius = corners };
            OutputLayoutVisuals.Resource(shade, Border.BackgroundProperty, "NfcMemoryPanelSurfaceBrush");
            panel.Children.Add(shade);
        }
        return panel;
    }

    /// <summary>Marks only the output ranges of the selected issue.</summary>
    private sealed class RangeMarkers : Panel
    {
        private readonly OutputLayoutNodeViewModel _node;

        internal RangeMarkers(OutputLayoutNodeViewModel node, IReadOnlyList<OutputLayoutDisplayRange> issues)
        {
            _node = node;
            IsHitTestVisible = false;
            foreach (OutputLayoutDisplayRange issue in issues.Where(issue => node.Intersects([issue])))
            {
                var marker = new Border
                {
                    DataContext = issue,
                    BorderThickness = new Thickness(2),
                    Classes = { "layoutIssueMarker" },
                };
                OutputLayoutVisuals.Resource(marker, Border.BorderBrushProperty, "NfcAccentStrongBrush");
                Children.Add(marker);
            }
        }

        private double X(double address, double width)
        {
            return width * _node.Node.Ranges.Sum(part => Math.Clamp(address - part.Start, 0, part.Length)) / _node.Length;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (Control marker in Children)
            {
                if (marker.DataContext is OutputLayoutDisplayRange issue)
                {
                    // A few bytes in a large image would otherwise round to an invisible mark.
                    double left = X(issue.Start, finalSize.Width);
                    double markWidth = Math.Min(finalSize.Width, Math.Max(3, X(issue.EndExclusive, finalSize.Width) - left));
                    marker.Arrange(new Rect(Math.Min(left, finalSize.Width - markWidth), 0, markWidth, finalSize.Height));
                }
            }
            return finalSize;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach ((Button Button, TextBlock Label, bool Selected) segment in _segments) { segment.Button.Measure(new Size(double.PositiveInfinity, _height)); }
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : 400, _height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Nodes.Count == 0) { return finalSize; }
        double width = finalSize.Width;
        int selectedIndex = _segments.FindIndex(segment => segment.Selected);
        double[] sizes = AllocateWidths([.. Nodes.Select(node => node.Length)], width, selectedIndex,
            selectedIndex >= 0 ? _segments[selectedIndex].Label.TextLayout.WidthIncludingTrailingWhitespace : 0, _height == 36);
        double x = 0;
        for (int i = 0; i < Nodes.Count; i++)
        {
            (Button Button, TextBlock Label, bool Selected) segment = _segments[i];
            double size = sizes[i];
            segment.Label.Opacity = segment.Label.DesiredSize.Width + 6 <= size
                ? segment.Button.Classes.Contains("dimmed") ? 0.72 : 1 : 0;
            // Edges snap to pixels, halves upward, as the browser snaps the reference.
            double left = Math.Round(x, MidpointRounding.AwayFromZero);
            double right = Math.Round(x + size, MidpointRounding.AwayFromZero);
            segment.Button.Arrange(new Rect(left, (finalSize.Height - _height) / 2, right - left, _height));
            x += size;
        }
        return finalSize;
    }

    internal static double[] AllocateWidths(IReadOnlyList<long> lengths, double width, int selectedIndex,
        double selectedLabelWidth, bool isTopLevel)
    {
        double minimum = Math.Min(2, width / lengths.Count);
        double[] floors = [.. lengths.Select((_, i) => i == selectedIndex
            ? Math.Min(selectedLabelWidth + 18, Math.Max(minimum, width - (minimum * (lengths.Count - 1)))) : minimum)];
        double total = lengths.Sum(length => (double)length);
        double[] weights = [.. lengths.Select(length => Math.Max(length / total, isTopLevel ? 0.17 : 0))];
        // A segment keeps its padding (selected) or its divider before it takes a share of the rest.
        double[] bases = [.. lengths.Select((_, i) => i == selectedIndex ? 18d : i < lengths.Count - 1 ? 1 : 0)];
        double[] sizes = new double[lengths.Count];
        var remaining = Enumerable.Range(0, lengths.Count).ToList();
        double available = width - bases.Sum();
        while (remaining.Count > 0)
        {
            double weight = remaining.Sum(i => weights[i]);
            int[] constrained = [.. remaining.Where(i => bases[i] + (available * weights[i] / weight) < floors[i])];
            if (constrained.Length == 0)
            {
                foreach (int i in remaining) { sizes[i] = bases[i] + (available * weights[i] / weight); }
                break;
            }
            foreach (int i in constrained) { sizes[i] = floors[i]; available -= sizes[i] - bases[i]; _ = remaining.Remove(i); }
        }
        return sizes;
    }
}
