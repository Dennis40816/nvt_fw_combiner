using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Markup.Xaml.Styling;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>One proportional bar for one list of display nodes, independent of physical discontinuities.</summary>
internal sealed class OutputLayoutBar : Panel
{
    private readonly List<(Button Button, TextBlock Label, bool Selected)> _segments = [];
    private readonly double _height;

    internal OutputLayoutBar(IReadOnlyList<OutputLayoutNodeViewModel> nodes, int selectedIndex,
        string indexPath, Action<int> toggle, IReadOnlyList<OutputLayoutDisplayRange> issues)
    {
        Nodes = nodes;
        _height = indexPath.Length == 0 ? 36 : 28;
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
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var mask = new Border { Classes = { "layoutNodeMask" }, IsHitTestVisible = false };
            OutputLayoutVisuals.Resource(mask, Border.BackgroundProperty, "NfcMemoryPanelSurfaceBrush");
            var content = new Border
            {
                ClipToBounds = true,
                Child = new Panel { Children = { Paint(node), mask, label, new RangeMarkers(node, issues) } },
            };
            OutputLayoutVisuals.Resource(content, Border.CornerRadiusProperty, "NfcCompactCornerRadius");
            var button = new Button
            {
                Classes = { "layoutNodeSegment" },
                Content = content,
                DataContext = node,
                Focusable = false
            };
            OutputLayoutVisuals.Resource(button, Button.BackgroundProperty, node.IsHatched ? "NfcMemoryTrackBrush" : node.FillBrushKey);
            mask.IsVisible = selectedIndex >= 0 && !selected;
            if (mask.IsVisible) { OutputLayoutVisuals.Resource(label, TextBlock.ForegroundProperty, "NfcTextStrongBrush"); }
            button.Classes.Set("selected", selected);
            button.Classes.Set("problem", node.HasProblem);
            button.Classes.Set("dimmed", selectedIndex >= 0 && !selected);
            OutputLayoutVisuals.Name(button, node.AccessibleName, $"OutputLayout.Segment.{indexPath}{i}");
            button.Click += (_, _) => toggle(index);
            Children.Add(button);
            _segments.Add((button, label, selected));
        }
    }

    internal IReadOnlyList<OutputLayoutNodeViewModel> Nodes { get; }

    internal static Control Paint(OutputLayoutNodeViewModel node)
    {
        var fill = new Border { Classes = { "layoutNodePaint" } };
        OutputLayoutVisuals.Resource(fill, Border.BackgroundProperty,
            node.IsHatched ? "NfcMemoryTrackBrush" : node.FillBrushKey);
        var panel = new Panel { Children = { fill } };
        if (node.IsHatched)
        {
            var hatch = new Border();
            OutputLayoutVisuals.Resource(hatch, Border.BackgroundProperty, "KeptDiagonalStripeBrush");
            panel.Children.Add(hatch);
        }
        else if (node.ShadeOpacity > 0)
        {
            var shade = new Border { Opacity = node.ShadeOpacity };
            OutputLayoutVisuals.Resource(shade, Border.BackgroundProperty, "NfcMemoryPanelSurfaceBrush");
            panel.Children.Add(shade);
        }
        return panel;
    }

    /// <summary>Marks the node's end flags and the output ranges of the selected issue.</summary>
    private sealed class RangeMarkers : Panel
    {
        private readonly OutputLayoutNodeViewModel _node;

        internal RangeMarkers(OutputLayoutNodeViewModel node, IReadOnlyList<OutputLayoutDisplayRange> issues)
        {
            _node = node;
            IsHitTestVisible = false;
            foreach (MemoryLayoutEndFlag flag in node.Node.EndFlags)
            {
                global::Avalonia.Controls.Shapes.Rectangle marker = new()
                {
                    DataContext = flag,
                    StrokeThickness = 1.5,
                    Classes = { "layoutEndFlagMarker" },
                };
                string brush = flag.IsMismatch ? "NfcWarningAccentStrongBrush" : "NfcTextStrongBrush";
                OutputLayoutVisuals.Resource(marker, global::Avalonia.Controls.Shapes.Shape.StrokeProperty, brush);
                if (flag.IsPending || flag.IsExpected) { marker.StrokeDashArray = [2, 2]; }
                else { OutputLayoutVisuals.Resource(marker, global::Avalonia.Controls.Shapes.Shape.FillProperty, brush); }
                Children.Add(marker);
            }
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
                    continue;
                }
                MemoryLayoutEndFlag flag = (MemoryLayoutEndFlag)marker.DataContext!;
                ByteRange range = flag.OutputRange.Range;
                double position = flag.IsPending ? range.Start : flag.IsExpected ? flag.ExpectedMarker!.Value : flag.Marker!.Value;
                double x = X(position, finalSize.Width);
                double width = flag.IsPending ? Math.Max(2, finalSize.Width * range.Length / _node.Length) : 2;
                marker.Arrange(new Rect(Math.Clamp(x, 0, Math.Max(0, finalSize.Width - width)), 2,
                    Math.Min(width, finalSize.Width), Math.Max(0, finalSize.Height - 4)));
            }
            return finalSize;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = Math.Ceiling(_height * 1.24) + 2;
        foreach ((Button Button, TextBlock Label, bool Selected) segment in _segments) { segment.Button.Measure(new Size(double.PositiveInfinity, height)); }
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : 400, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Nodes.Count == 0) { return finalSize; }
        double width = finalSize.Width;
        double minimum = Math.Min(2, width / Nodes.Count);
        double[] floors = [.. _segments.Select(segment => segment.Selected
            ? Math.Min(segment.Label.DesiredSize.Width + 18, Math.Max(minimum, width - (minimum * (Nodes.Count - 1)))) : minimum)];
        double extra = Math.Max(0, width - floors.Sum());
        double total = Nodes.Sum(node => (double)node.Length);
        double x = 0;
        for (int i = 0; i < Nodes.Count; i++)
        {
            (Button Button, TextBlock Label, bool Selected) segment = _segments[i];
            double size = floors[i] + (extra * Nodes[i].Length / total);
            segment.Label.Opacity = segment.Label.DesiredSize.Width + 12 <= size
                ? segment.Button.Classes.Contains("dimmed") ? 0.72 : 1 : 0;
            double height = segment.Selected ? _height * 1.24 : _height;
            segment.Button.Arrange(new Rect(x, (finalSize.Height - height) / 2, size, height));
            x += size;
        }
        return finalSize;
    }
}
