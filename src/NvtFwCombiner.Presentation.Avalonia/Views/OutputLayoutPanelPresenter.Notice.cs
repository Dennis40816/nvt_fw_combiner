// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

internal sealed partial class OutputLayoutPanelPresenter
{
    /// <summary>Refreshes the notice without rebuilding the map and its zoom state.</summary>
    internal void RefreshIssueText()
    {
        BuildNotice(_owner.Model?.Notice);
    }

    /// <summary>The host leaves out the input errors that Issues lists.</summary>
    private void BuildInputErrors(OutputLayoutPanelModel? model)
    {
        StackPanel target = Find<StackPanel>("LayoutInputErrors");
        target.Children.Clear();
        foreach (string error in model?.InputErrors ?? [])
        {
            target.Children.Add(OutputLayoutVisuals.Text(error, "captionText"));
        }
        target.IsVisible = target.Children.Count > 0;
    }

    private void BuildNotice(OutputLayoutNotice? notice)
    {
        StackPanel target = Find<StackPanel>("LayoutNotice");
        target.Children.Clear();
        if (_owner.Model is { CanShowMap: true } model)
        {
            foreach (OutputLayoutNodeViewModel gap in Flatten(model.Nodes).Where(node => node.IsHatched))
            {
                foreach (MemoryRegionFact fact in gap.Facts.Skip(gap.Facts.Count - gap.Node.EndFlags.Count))
                {
                    target.Children.Add(OutputLayoutVisuals.Fact(fact.Label, fact.Value));
                }
            }
        }
        target.IsVisible = notice is not null || target.Children.Count > 0;
        if (notice is null) { return; }
        target.Children.Add(OutputLayoutVisuals.Text(notice.Title, "bodyEmphasisText"));
        if (notice.AreDetailsListedIn(_owner.IssueSnapshot))
        {
            return;
        }
        StackPanel reason = OutputLayoutVisuals.Stack();
        TextBlock message = OutputLayoutVisuals.Text(notice.Reason, "captionText");
        if (_owner.Model?.MappingBlocker?.Detail is { Length: > 0 } detail) { ToolTip.SetTip(message, detail); }
        reason.Children.Add(message);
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
                OutputLayoutNoticeKind.Blocked => "NfcToolCriticalBorderBrush",
                OutputLayoutNoticeKind.Unavailable => "NfcWarningAccentStrongBrush",
                OutputLayoutNoticeKind.Waiting => "NfcMemoryPanelBorderBrush",
                _ => throw new ArgumentOutOfRangeException(nameof(notice)),
            });
        frame.Children.Insert(0, outline);
        target.Children.Add(frame);
    }

    private static IEnumerable<OutputLayoutNodeViewModel> Flatten(IEnumerable<OutputLayoutNodeViewModel> nodes)
    {
        return nodes.SelectMany(node => Flatten(node.Children).Prepend(node));
    }
}
