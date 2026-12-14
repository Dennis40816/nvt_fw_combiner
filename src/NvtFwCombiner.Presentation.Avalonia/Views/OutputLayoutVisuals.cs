// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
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

    internal static Grid MarkerGrid(string columns)
    {
        Grid grid = Grid($"Auto,{columns}");
        grid.ColumnDefinitions[0].SharedSizeGroup = "OutputLayoutMarker";
        return grid;
    }

    internal static double MeasurePinWidth(Canvas host, string number)
    {
        // Measure in the actual theme/font scope, including the outline and horizontal padding.
        Border pin = Pin(number);
        host.Children.Add(pin);
        pin.Measure(Size.Infinity);
        double width = pin.DesiredSize.Width;
        _ = host.Children.Remove(pin);
        return width;
    }

    internal static Border Pin(string number)
    {
        TextBlock text = Text(number, "captionText");
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.VerticalAlignment = VerticalAlignment.Center;
        text.TextWrapping = TextWrapping.NoWrap;
        return new()
        {
            Classes = { "outputLayoutPin" },
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = text,
        };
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

    internal static TextBlock FillLabel(string title, string role, string foreground)
    {
        var label = new TextBlock
        {
            Text = title,
            Classes = { role },
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        Resource(label, TextBlock.ForegroundProperty, foreground);
        return label;
    }

    internal static Border ZoomFill(CtrlRamZoomFill fill)
    {
        var block = new Border { DataContext = fill };
        Resource(block, Border.BackgroundProperty, fill.ResourceKey);
        if (fill.IsKept)
        {
            var hatch = new Border();
            Resource(hatch, Border.BackgroundProperty, "LayoutPartKeptHatch");
            block.Child = hatch;
        }
        return block;
    }

    internal static Border Block(OutputLayoutPanel owner, MemoryCoverageSegmentViewModel segment)
    {
        // Supporting regions keep their place on the scale but stay blank.
        var block = new Border { DataContext = segment, Height = 34, IsHitTestVisible = false };
        if (!segment.IsPrimaryContent) { return block; }
        var content = new Panel { Children = { Fill(owner, segment) } };
        if (OutputLayoutPanelRow.GroupFor(segment) != OutputLayoutGroupKind.NotWritten)
        {
            TextBlock label = FillLabel(segment.DisplayTitle, "bodyEmphasisText", segment.FillLabelForegroundResourceKey);
            label.TextWrapping = TextWrapping.NoWrap;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(label);
        }
        block.Classes.Add("outputLayoutBlock");
        block.Classes.Add("memoryCoverageLinkedRow");
        block.Child = content;
        block.ClipToBounds = true;
        return block;
    }

    internal static Control Fill(OutputLayoutPanel owner, MemoryCoverageSegmentViewModel segment)
    {
        if (OutputLayoutPanelRow.GroupFor(segment) == OutputLayoutGroupKind.NotWritten)
        {
            return new Border
            {
                Classes = { "memoryCoverageFill" },
                DataContext = segment,
                IsHitTestVisible = false,
            };
        }

        var template = (IDataTemplate)owner.FindResource("MemoryCoverageSegmentBarTemplate")!;
        Control fill = template.Build(segment)!;
        fill.DataContext = segment;
        fill.IsHitTestVisible = false;
        if (owner.Model?.MappingFillBrushKey(segment) is { } brush)
        {
            Resource(fill, Border.BackgroundProperty, brush);
        }
        return fill;
    }

    internal static Border Swatch(OutputLayoutPanel owner, MemoryCoverageSegmentViewModel segment, bool neutral = false)
    {
        var swatch = new Border { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Center };
        if (neutral)
        {
            Resource(swatch, Border.BackgroundProperty, "NfcMemoryNeutralFillBrush");
            return swatch;
        }

        var parts = new ProportionalStackPanel { IsHitTestVisible = false };
        foreach (MemoryCoverageSegmentViewModel part in segment.Parts)
        {
            Control fill = Fill(owner, part);
            fill.Height = double.NaN;
            ProportionalStackPanel.SetWeight(fill, part.BarWidth);
            parts.Children.Add(fill);
        }
        swatch.ClipToBounds = true;
        swatch.Child = parts;
        return swatch;
    }

    internal static Control Indent(Control child)
    {
        Grid grid = Grid("Auto,*");
        var spacer = new Border();
        Resource(spacer, Layoutable.WidthProperty, "NfcSpace24");
        grid.Children.Add(spacer);
        global::Avalonia.Controls.Grid.SetColumn(child, 1);
        grid.Children.Add(child);
        return grid;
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
