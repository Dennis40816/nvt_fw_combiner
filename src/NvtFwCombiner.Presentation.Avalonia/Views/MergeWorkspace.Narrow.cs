// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class MergeWorkspace
{
    /// <summary>A window narrower than this moves the right column into a bottom bar.</summary>
    internal const double NarrowBelowWidth = 1000;

    // The open list may cover at most this share of the workspace; it scrolls inside that.
    private const double NarrowListHeightShare = 0.4;
    private const double MinimumRailClearance = 160;

    private bool _isNarrow;

    private MergeIssueToggleButton IssueToggle => this.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;

    private IssueList Issues => this.FindControl<IssueList>("MergeIssues")!;

    private void InitializeNarrowLayout()
    {
        IssueToggle.IsCheckedChanged += (_, _) => SyncIssueListVisibility();
        Issues.PropertyChanged += (_, change) =>
        {
            if (change.Property == IssueList.ModelProperty || change.Property == IssueList.LabelsProperty ||
                change.Property == IssueList.EmptyMessageProperty)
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
        ReserveRailSpace(narrow);
        if (narrow)
        {
            Issues.MaxHeight = Math.Floor(Bounds.Height * NarrowListHeightShare);
        }
    }

    private void ApplyLayoutMode()
    {
        Grid content = this.FindControl<Grid>("MergeContentGrid")!;
        StackPanel input = this.FindControl<StackPanel>("MergeInputColumn")!;
        StackPanel wide = this.FindControl<StackPanel>("MergeWideColumn")!;
        Control header = this.FindControl<Control>("MergePageHeader")!;
        ContentControl wideOutput = this.FindControl<ContentControl>("MergeWideOutputHost")!;
        ContentControl narrowOutput = this.FindControl<ContentControl>("MergeNarrowOutputHost")!;
        ContentControl wideIssues = this.FindControl<ContentControl>("MergeWideIssuesHost")!;
        ContentControl narrowIssues = this.FindControl<ContentControl>("MergeNarrowIssuesHost")!;

        // Detach before attaching: each card retains its model, bindings and local interaction state.
        MoveContent(_isNarrow ? wideOutput : narrowOutput, _isNarrow ? narrowOutput : wideOutput);
        MoveContent(_isNarrow ? wideIssues : narrowIssues, _isNarrow ? narrowIssues : wideIssues);
        content.ColumnDefinitions[1].Width = _isNarrow ? new GridLength(0) : new GridLength(430);
        Grid.SetColumnSpan(header, _isNarrow ? 2 : 1);
        Grid.SetColumnSpan(input, _isNarrow ? 2 : 1);
        wide.IsVisible = !_isNarrow;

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
        Issues.IsVisible = !_isNarrow || IssueToggle.IsChecked == true || !string.IsNullOrEmpty(Issues.EmptyMessage);
    }

    private void SyncIssueSummary()
    {
        IssueListTextResources text = new IssueListTextResources((Issues.Labels as ShellTextResources)?.Language ?? ShellLanguage.English);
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
        // The findings toggle stays hidden without findings; the host owns the ready empty-state message.
        IssueToggle.IsVisible = _isNarrow && counts.Count > 0;
        if (counts.Count == 0)
        {
            IssueToggle.IsChecked = false;
        }
        SyncIssueListVisibility();
    }

    private static void MoveContent(ContentControl source, ContentControl destination)
    {
        if (source.Content is not Control content)
        {
            return;
        }

        // Detached content loses its inherited DataContext, and its bindings would clear the panel model and the opened groups.
        IInputElement? focused = TopLevel.GetTopLevel(source)?.FocusManager?.GetFocusedElement();
        bool keepsFocus = focused is Visual visual && (ReferenceEquals(visual, content) || content.IsVisualAncestorOf(visual));
        // Read the ring before detaching: detaching clears :focus-visible, and a plain Focus() would not bring it back.
        NavigationMethod method = focused is StyledElement { Classes: var classes } && classes.Contains(":focus-visible")
            ? NavigationMethod.Directional
            : NavigationMethod.Unspecified;
        object? context = content.DataContext;
        content.DataContext = context;
        source.Content = null;
        destination.Content = content;
        content.ClearValue(StyledElement.DataContextProperty);
        if (keepsFocus)
        {
            Dispatcher.UIThread.Post(() => focused?.Focus(method), DispatcherPriority.Input);
        }
    }

    private void ReserveRailSpace(bool narrow)
    {
        StackPanel? rail = TopLevel.GetTopLevel(this)?.FindControl<StackPanel>("CompositionBuildActionRail");
        Grid content = this.FindControl<Grid>("MergeContentGrid")!;
        ContentControl bottom = this.FindControl<ContentControl>("MergeNarrowIssuesHost")!;
        // Scrollable bottom space keeps the last row reachable without shrinking the viewport.
        content.Margin = new Thickness(0, 0, 0, Math.Max(120, (rail?.Bounds.Height ?? 0) + 16));
        bottom.Margin = narrow
            ? new Thickness(0, 0, Math.Max(MinimumRailClearance, (rail?.Bounds.Width ?? 0) + 8), 0)
            : default;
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
