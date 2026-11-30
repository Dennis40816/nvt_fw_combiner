// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class OutputLayoutPanel
{
    internal static readonly StyledProperty<CompositionIssueSnapshot?> IssueSnapshotProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, CompositionIssueSnapshot?>(nameof(IssueSnapshot));
    internal static readonly StyledProperty<IReadOnlyList<OutputLayoutDisplayRange>?> SelectedIssueRangesProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, IReadOnlyList<OutputLayoutDisplayRange>?>(nameof(SelectedIssueRanges));

    private const double MinimumHighlightWidth = 3;

    internal CompositionIssueSnapshot? IssueSnapshot
    {
        get => GetValue(IssueSnapshotProperty);
        set => SetValue(IssueSnapshotProperty, value);
    }

    internal IReadOnlyList<OutputLayoutDisplayRange>? SelectedIssueRanges
    {
        get => GetValue(SelectedIssueRangesProperty);
        set => SetValue(SelectedIssueRangesProperty, value);
    }

    private void InitializeIssuePresentation()
    {
        this.FindControl<Canvas>("LayoutIssueHighlights")!.SizeChanged += (_, _) => RefreshIssueHighlights();
        RefreshIssueHighlights();
    }

    private void RefreshIssueHighlights()
    {
        Canvas highlights = this.FindControl<Canvas>("LayoutIssueHighlights")!;
        highlights.Children.Clear();
        if (Model is not { Notice: null } model || SelectedIssueRanges is not { Count: > 0 } selected) { return; }
        OutputLayoutDisplayRange[] ranges = [.. model.Segments.Select(model.RangeFor).OfType<OutputLayoutDisplayRange>()];
        string[] spaces = [.. model.Segments.Concat(model.RowSegments)
            .Concat(model.LaneLinks.SelectMany(static link => link.Lane.Ranges))
            .Select(model.RangeFor).OfType<OutputLayoutDisplayRange>()
            .Select(static range => range.Space).Distinct(StringComparer.Ordinal)];
        if (ranges.Length == 0 || spaces.Length != 1) { return; }
        long start = ranges.Min(static range => range.Start);
        long end = ranges.Max(static range => range.EndExclusive);
        if (end <= start) { return; }
        foreach (OutputLayoutDisplayRange range in selected.Where(range => range.Space == spaces[0]))
        {
            long left = Math.Max(start, range.Start);
            long right = Math.Min(end, range.EndExclusive);
            if (right <= left) { continue; }
            // A few bytes in a large image would otherwise round to an invisible mark.
            double width = Math.Min(highlights.Bounds.Width,
                Math.Max(MinimumHighlightWidth, highlights.Bounds.Width * (right - left) / (end - start)));
            var marker = new Border
            {
                Classes = { "outputLayoutBlock", "active" },
                DataContext = range,
                IsHitTestVisible = false,
                Height = highlights.Bounds.Height,
                Width = width,
            };
            Canvas.SetLeft(marker,
                Math.Min(highlights.Bounds.Width - width, highlights.Bounds.Width * (left - start) / (end - start)));
            highlights.Children.Add(marker);
        }
    }
}
