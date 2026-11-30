// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class MergeWorkspace
{
    /// <summary>A window narrower than this moves the right column into a bottom bar.</summary>
    internal const double NarrowBelowWidth = 1000;

    // The open list may cover at most this share of the workspace; it scrolls inside that.
    private const double NarrowListHeightShare = 0.4;
    private const double NarrowButtonsWidth = 220;

    private bool _isNarrow;

    private MergeIssueToggleButton IssueToggle => this.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;

    private IssueList Issues => this.FindControl<IssueList>("MergeIssues")!;

    private void InitializeNarrowLayout()
    {
        IssueToggle.IsCheckedChanged += (_, _) => SyncIssueListVisibility();
        Issues.PropertyChanged += (_, change) =>
        {
            if (change.Property == IssueList.ModelProperty || change.Property == IssueList.LabelsProperty)
            {
                SyncIssueSummary();
            }
        };
        AddHandler(KeyDownEvent, CloseIssueListKeyDown);
        SyncIssueSummary();
    }

    private void SyncLayoutMode()
    {
        // Every layout pass reaches here; a hidden Merge page is laid out when it is shown.
        if (!IsEffectivelyVisible) { return; }
        bool narrow = TopLevel.GetTopLevel(this) is { } window && window.ClientSize.Width < NarrowBelowWidth;
        if (narrow != _isNarrow)
        {
            _isNarrow = narrow;
            ApplyLayoutMode();
        }
        if (narrow)
        {
            Issues.MaxHeight = Math.Floor(Bounds.Height * NarrowListHeightShare);
        }
    }

    private void ApplyLayoutMode()
    {
        ScrollViewer main = this.FindControl<ScrollViewer>("MergeMainScroll")!;
        Grid column = this.FindControl<Grid>("MergeIssueColumn")!;
        TextBlock fileName = this.FindControl<TextBlock>("MergeOutputFileName")!;
        StackPanel buttons = this.FindControl<StackPanel>("MergeOutputButtons")!;

        Grid.SetRowSpan(main, _isNarrow ? 1 : 2);
        Grid.SetColumnSpan(main, _isNarrow ? 2 : 1);
        Grid.SetRow(column, _isNarrow ? 1 : 0);
        Grid.SetRowSpan(column, _isNarrow ? 1 : 2);
        Grid.SetColumn(column, _isNarrow ? 0 : 1);
        Grid.SetColumnSpan(column, _isNarrow ? 2 : 1);
        column.RowDefinitions[0].Height = _isNarrow ? GridLength.Auto : GridLength.Star;

        // One row in the bar: issue count, file name, then the output actions.
        fileName.Margin = new Thickness(0, 0, 0, _isNarrow ? 0 : 8);
        Grid.SetRow(buttons, _isNarrow ? 0 : 1);
        Grid.SetColumn(buttons, _isNarrow ? 2 : 0);
        Grid.SetColumnSpan(buttons, _isNarrow ? 1 : 3);
        buttons.Width = _isNarrow ? NarrowButtonsWidth : double.NaN;

        IssueToggle.IsChecked = false;
        if (!_isNarrow)
        {
            // Hands the height limit back to the list style.
            Issues.ClearValue(Layoutable.MaxHeightProperty);
        }
        SyncIssueSummary();
        SyncIssueListVisibility();
    }

    private void SyncIssueListVisibility()
    {
        Issues.IsVisible = !_isNarrow || IssueToggle.IsChecked == true;
    }

    private void SyncIssueSummary()
    {
        var text = new IssueListTextResources((Issues.Labels as ShellTextResources)?.Language ?? ShellLanguage.English);
        long errors = Issues.Model?.ErrorCount ?? 0;
        long warnings = Issues.Model?.WarningCount ?? 0;
        List<string> counts = [];
        if (errors > 0)
        {
            counts.Add(text.Summary(IssueListSeverity.Error, errors));
        }
        if (warnings > 0)
        {
            counts.Add(text.Summary(IssueListSeverity.Warning, warnings));
        }
        string summary = string.Join(" · ", counts);
        IssueToggle.Content = summary;
        AutomationProperties.SetName(IssueToggle, summary);
        // As in the wide layout, nothing is shown without findings. A zero would contradict a blocked Build
        // whose reason has no published finding.
        IssueToggle.IsVisible = _isNarrow && counts.Count > 0;
        if (counts.Count == 0)
        {
            IssueToggle.IsChecked = false;
        }
        PlaceFileName();
    }

    // Without the count button the file name starts at the edge of the bar, with no empty column before it.
    private void PlaceFileName()
    {
        TextBlock fileName = this.FindControl<TextBlock>("MergeOutputFileName")!;
        bool besideCount = IssueToggle.IsVisible;
        Grid.SetColumn(fileName, besideCount ? 1 : 0);
        Grid.SetColumnSpan(fileName, !_isNarrow ? 3 : besideCount ? 1 : 2);
    }

    // The list consumes the first Escape to close the row details; the next one closes the list.
    private void CloseIssueListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _isNarrow && IssueToggle.IsChecked == true)
        {
            IssueToggle.IsChecked = false;
            _ = IssueToggle.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    // A slot or Build badge selects a row; in the bar the list has to open before the row can take focus.
    private void OpenIssueListWhenNarrow()
    {
        if (_isNarrow)
        {
            IssueToggle.IsChecked = true;
            UpdateLayout();
        }
    }
}
