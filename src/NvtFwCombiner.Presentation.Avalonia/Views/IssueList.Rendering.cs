// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class IssueList
{
    private void Rebuild()
    {
        Button? focused = Rows.FirstOrDefault(static row => row.IsFocused);
        int index = focused is null ? -1 : IssueListRows.Children.IndexOf(focused);
        string? key = focused?.CommandParameter as string;
        NavigationMethod method = ModalInitialFocus.ReturnMethod(focused);
        IssueListTitle.Text = Text.Title;
        AutomationProperties.SetName(this, Text.Title);
        BuildSummary(IssueListErrors, IssueListSeverity.Error, Model?.ErrorCount ?? 0);
        BuildSummary(IssueListWarnings, IssueListSeverity.Warning, Model?.WarningCount ?? 0);
        IssueListRows.Children.Clear();
        // The host owns the visibility of the list itself.
        bool hasRows = Model is { Issues.Count: > 0 };
        EmptyText.Text = EmptyMessage;
        EmptyText.IsVisible = !hasRows && !string.IsNullOrEmpty(EmptyMessage);
        IssueListCard.IsVisible = hasRows || EmptyText.IsVisible;
        if (Model is not { Issues.Count: > 0 } model) { return; }

        var template = (IDataTemplate)this.FindResource("IssueRow")!;
        // Build synchronously so selection and focus can follow a replacement before layout.
        foreach (IssueListItem issue in model.Issues.OrderBy(static issue => issue.Severity))
        {
            var row = (Button)template.Build(issue)!;
            row.DataContext = issue;
            row.Command = _select;
            IssueListRows.Children.Add(row);
        }
        IssueListRows.Children[^1].Classes.Add("last");
        RefreshSelection();
        RestoreRowFocus(key, index, method);
    }

    private void OpenHex(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: IssueListHexLocation location })
        {
            e.Handled = true;
            location.Open();
        }
    }

    private void RefreshSelection()
    {
        IssueListTextResources text = Text;
        foreach (Button button in Rows)
        {
            var item = (IssueListItem)button.DataContext!;
            bool selected = SelectedKey == item.Key;
            button.Classes.Set("selected", selected);
            AutomationProperties.SetName(button, text.IssueName(item, selected));
            AutomationProperties.SetHelpText(button, selected ? text.Selected : text.NotSelected);
        }
    }

    private void BuildSummary(StackPanel panel, IssueListSeverity severity, long count)
    {
        panel.Children.Clear();
        panel.IsVisible = count > 0;
        AutomationProperties.SetName(panel, Text.Summary(severity, count));
        panel.Children.Add(SeverityIcon(severity));
        panel.Children.Add(new TextBlock
        {
            Classes = { "issueListCount", SeverityClass(severity) },
            Text = count.ToString(CultureInfo.InvariantCulture),
        });
    }

    internal static ShapePath SeverityIcon(IssueListSeverity severity)
    {
        var icon = new ShapePath
        {
            Classes = { "issueListSeverity", SeverityClass(severity) },
            Data = Geometry.Parse(IssueCardViewModel.SeverityIconPath(severity == IssueListSeverity.Error)),
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Top,
        };
        AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
        return icon;
    }

    private static string SeverityClass(IssueListSeverity severity)
    {
        return severity == IssueListSeverity.Error ? "error" : "warning";
    }
}
