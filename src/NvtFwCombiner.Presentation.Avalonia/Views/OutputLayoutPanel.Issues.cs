// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class OutputLayoutPanel
{
    internal static readonly StyledProperty<CompositionIssueSnapshot?> IssueSnapshotProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, CompositionIssueSnapshot?>(nameof(IssueSnapshot));
    internal static readonly StyledProperty<IReadOnlyList<OutputLayoutDisplayRange>?> SelectedIssueRangesProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, IReadOnlyList<OutputLayoutDisplayRange>?>(nameof(SelectedIssueRanges));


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

}
