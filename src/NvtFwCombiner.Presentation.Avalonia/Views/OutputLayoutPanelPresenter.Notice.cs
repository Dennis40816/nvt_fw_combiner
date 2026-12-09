// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

internal sealed partial class OutputLayoutPanelPresenter
{
    /// <summary>Refreshes input feedback without rebuilding the map and its zoom state.</summary>
    internal void RefreshIssueText()
    {
        BuildInputErrors(_owner.Model);
        BuildNotice(_owner.Model?.Notice);
    }

    private void BuildInputErrors(OutputLayoutPanelModel? model)
    {
        StackPanel target = Find<StackPanel>("LayoutInputErrors");
        target.Children.Clear();
        for (int index = 0; model is not { BlockingInputIssueCount: > 0 } && index < (model?.InputErrors.Count ?? 0); index++)
        {
            bool listed = index < model!.InputErrorSlotIds.Count &&
                MergeIssueProjection.ContainsInputDetail(_owner.IssueSnapshot, model.InputErrorSlotIds[index], requireError: true);
            if (!listed) { target.Children.Add(OutputLayoutVisuals.Text(model!.InputErrors[index], "captionText")); }
        }
        target.IsVisible = target.Children.Count > 0;
    }

    private void BuildNotice(OutputLayoutNotice? notice)
    {
        StackPanel target = Find<StackPanel>("LayoutNotice");
        target.Children.Clear();
        target.IsVisible = notice is not null;
        if (notice is null) { return; }
        target.Children.Add(OutputLayoutVisuals.Text(notice.Title, "bodyEmphasisText"));
        if (notice.Details is { Count: > 0 } details && details.All(detail =>
            _owner.IssueSnapshot?.Occurrences.Any(occurrence =>
                occurrence.Severity is CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning &&
                occurrence.Details.Contains(detail)) == true))
        {
            return;
        }
        StackPanel reason = OutputLayoutVisuals.Stack();
        reason.Children.Add(OutputLayoutVisuals.Text(notice.Reason, "captionText"));
        var frame = new Panel { MinHeight = 34, Children = { OutputLayoutVisuals.Inset(reason, "NfcSpace8") } };
        var outline = new global::Avalonia.Controls.Shapes.Rectangle
        {
            IsHitTestVisible = false,
            StrokeThickness = 2,
            StrokeDashArray = notice.Kind == OutputLayoutNoticeKind.Unavailable ? null : [3, 3],
        };
        OutputLayoutVisuals.Resource(outline, global::Avalonia.Controls.Shapes.Shape.StrokeProperty,
            notice.Kind switch
            {
                OutputLayoutNoticeKind.Blocked => "NfcCriticalBorderBrush",
                OutputLayoutNoticeKind.Unavailable => "NfcWarningAccentStrongBrush",
                OutputLayoutNoticeKind.Waiting => "NfcMemoryPanelBorderBrush",
                _ => throw new ArgumentOutOfRangeException(nameof(notice)),
            });
        frame.Children.Insert(0, outline);
        target.Children.Add(frame);
    }
}
