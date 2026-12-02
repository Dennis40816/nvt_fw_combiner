using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

internal sealed class IcEditorRowControl : UserControl
{
    public IcEditorRowControl()
    {
        DataContextChanged += (_, _) => BuildRow();
    }

    private void BuildRow()
    {
        if (DataContext is not IcEditorRow row)
        {
            Content = null;
            return;
        }
        int columns = row.Columns?.Count ?? (row.Fields.Count + 1);
        var grid = new Grid
        {
            ColumnSpacing = 8,
            MinHeight = row.IsHeading ? 28 : 42,
            Margin = new Thickness(0, row.IsHeading ? 4 : 0, 0, 0),
        };
        for (int index = 0; index < columns; index++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(index == 0 ? 1.2 : 1, GridUnitType.Star)));
        }
        if (row.Columns is { } labels)
        {
            for (int index = 0; index < labels.Count; index++)
            {
                Add(grid, Label(labels[index], true), index);
            }
        }
        else
        {
            Add(grid, Label(row.Label, row.IsHeading), 0);
            for (int index = 0; index < row.Fields.Count; index++)
            {
                Add(grid, new IcEditorFieldControl
                {
                    DataContext = row.Fields[index],
                    VerticalAlignment = VerticalAlignment.Center,
                }, index + 1);
            }
        }
        Content = grid;
    }

    private static TextBlock Label(string text, bool heading)
    {
        var label = new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            FontSize = heading ? 11 : 13,
            FontWeight = heading ? FontWeight.Normal : FontWeight.SemiBold,
        };
        _ = label.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension(heading ? "NfcTextMutedBrush" : "NfcTextStrongBrush"));
        return label;
    }

    private static void Add(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }
}
