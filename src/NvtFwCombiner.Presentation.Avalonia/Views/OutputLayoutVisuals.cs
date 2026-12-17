// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Visual construction only; colors and patterns reuse the existing memory templates.</summary>
internal static class OutputLayoutVisuals
{
    internal static int NavigationIndex(Key key, int current, int count)
    {
        return key == Key.Home ? 0 : key == Key.End ? count - 1 :
            Math.Clamp(current + (key is Key.Left or Key.Up ? -1 : 1), 0, count - 1);
    }

    internal static double Pixels(double width, double distance, long length)
    {
        return width * distance / length;
    }

    internal static void Place(Control block, double width, long length, long offset, long size)
    {
        Canvas.SetLeft(block, Pixels(width, offset, length));
        block.Width = Pixels(width, size, length);
    }

    internal static void Resource(AvaloniaObject target, AvaloniaProperty property, string key)
    {
        _ = target.Bind(property, new DynamicResourceExtension(key));
    }

    internal static StackPanel Stack(string spacing = "NfcSpace8")
    {
        var panel = new StackPanel();
        Resource(panel, StackPanel.SpacingProperty, spacing);
        return panel;
    }

    internal static Grid Grid(string columns)
    {
        var grid = new Grid { ColumnDefinitions = new(columns) };
        Resource(grid, global::Avalonia.Controls.Grid.ColumnSpacingProperty, "NfcSpace8");
        return grid;
    }

    internal static TextBlock Text(string? value, string role = "bodyText")
    {
        return new() { Text = value, Classes = { role }, TextWrapping = TextWrapping.Wrap };
    }

    internal static Path Chevron()
    {
        return new()
        {
            Classes = { "outputLayoutChevron" },
            Width = 16,
            Height = 16,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Data = Geometry.Parse("M 6,3 L 11,8 L 6,13"),
        };
    }

    internal static Control Inset(Control child, string spacing)
    {
        var grid = new Grid { ColumnDefinitions = new("Auto,*,Auto"), RowDefinitions = new("Auto,Auto,Auto") };
        var first = new Border();
        var last = new Border();
        Resource(first, Layoutable.WidthProperty, spacing);
        Resource(first, Layoutable.HeightProperty, spacing);
        Resource(last, Layoutable.WidthProperty, spacing);
        Resource(last, Layoutable.HeightProperty, spacing);
        global::Avalonia.Controls.Grid.SetColumn(last, 2);
        global::Avalonia.Controls.Grid.SetRow(last, 2);
        global::Avalonia.Controls.Grid.SetColumn(child, 1);
        global::Avalonia.Controls.Grid.SetRow(child, 1);
        grid.Children.Add(first);
        grid.Children.Add(child);
        grid.Children.Add(last);
        return grid;
    }

    internal static Grid Fact(string label, string? value)
    {
        Grid grid = Grid("94,*");
        grid.Children.Add(Text(label, "captionText"));
        TextBlock text = Text(value, "technicalValue");
        global::Avalonia.Controls.Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        return grid;
    }

    internal static void Name(Control target, string name, string id)
    {
        AutomationProperties.SetName(target, name);
        AutomationProperties.SetAutomationId(target, id);
    }
}
