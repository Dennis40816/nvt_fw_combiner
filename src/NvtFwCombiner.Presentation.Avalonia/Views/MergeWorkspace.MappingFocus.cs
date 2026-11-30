// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class MergeWorkspace
{
    private void InitializeMappingIssueReveal()
    {
        IssueList list = this.FindControl<IssueList>("MergeIssues")!;
        list.PropertyChanged += (_, e) =>
        {
            if (e.Property == IssueList.SelectedKeyProperty || e.Property == IssueList.ModelProperty)
            {
                bool scroll = e.Property == IssueList.SelectedKeyProperty;
                string? key = list.SelectedKey;
                Dispatcher.UIThread.Post(() =>
                {
                    if (list.SelectedKey == key)
                    {
                        RevealMappingIssue(key, scroll);
                    }
                }, DispatcherPriority.Background);
            }
        };
    }

    private void RevealMappingIssue(string? key, bool scroll)
    {
        string[] ids = Merge?.Issues.Projection.MappingRowIdsFor(key) ?? [];
        GeneralMappingRow? first = null;
        foreach (GeneralMappingRow row in this.GetVisualDescendants().OfType<GeneralMappingRow>())
        {
            bool selected = row.DataContext is GeneralMergeMappingViewModel mapping &&
                ids.Contains(mapping.MappingId, StringComparer.Ordinal);
            row.Classes.Set("issueSelected", selected);
            if (selected)
            {
                first ??= row;
            }
        }
        if (scroll)
        {
            // Focus stays in the issue list so its arrow keys and details keep working.
            first?.BringIntoView();
        }
    }
}
