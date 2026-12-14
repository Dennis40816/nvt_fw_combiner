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
        if (Model is not { CanShowMap: true } model || SelectedIssueRanges is not { Count: > 0 } selected) { return; }
        if (OutputLayoutPanelPresenter.DisplayScale(model) is not { Length: > 0 } scale) { return; }
        foreach (OutputLayoutDisplayRange range in selected.Where(range => range.Space == scale.Space))
        {
            long left = Math.Max(scale.Start, range.Start);
            long right = Math.Min(scale.EndExclusive, range.EndExclusive);
            if (right <= left) { continue; }
            // A few bytes in a large image would otherwise round to an invisible mark.
            double width = Math.Min(highlights.Bounds.Width,
                Math.Max(MinimumHighlightWidth, OutputLayoutVisuals.Pixels(highlights.Bounds.Width, right - left, scale.Length)));
            var marker = new Border
            {
                Classes = { "outputLayoutBlock", "active" },
                DataContext = range,
                IsHitTestVisible = false,
                Height = highlights.Bounds.Height,
                Width = width,
            };
            Canvas.SetLeft(marker,
                Math.Min(highlights.Bounds.Width - width, OutputLayoutVisuals.Pixels(highlights.Bounds.Width, left - scale.Start, scale.Length)));
            highlights.Children.Add(marker);
        }
    }
}
