// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using NvtFwCombiner.Application.MemoryLayout;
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

    internal static Grid Row(OutputLayoutPanel owner, string title, string address, string size,
        MemoryCoverageSegmentViewModel segment)
    {
        Grid grid = Grid("3,*,Auto,16");
        Border marker = Swatch(owner, segment);
        marker.Classes.Add("outputLayoutMarker");
        marker.Width = 3;
        marker.ClearValue(Layoutable.HeightProperty);
        Resource(marker, Border.CornerRadiusProperty, "NfcPillCornerRadius");
        grid.Children.Add(marker);
        StackPanel labels = Stack("NfcSpace2");
        labels.Children.Add(Text(title, "bodyEmphasisText"));
        labels.Children.Add(Text(address, "technicalValue"));
        if (segment.EndFlag is { IsPending: false, IsExpected: false } flag)
        {
            var strip = new Border { Child = Text(segment.EndFlagStripLabel, "technicalValue") };
            Resource(strip, Border.BackgroundProperty, flag.IsMismatch ? "NfcWarningSurfaceBrush" : "NfcSurfaceSubtleBrush");
            labels.Children.Add(strip);
        }
        global::Avalonia.Controls.Grid.SetColumn(labels, 1);
        grid.Children.Add(labels);
        StackPanel status = Stack("NfcSpace2");
        TextBlock badge = Text(OutputLayoutPanelText.From(owner.Labels ?? owner.Model?.Text).Badge(segment), "outputLayoutBadge");
        badge.Classes.Set("warning", segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Warning);
        badge.Classes.Set("error", segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Error);
        status.Children.Add(badge);
        status.Children.Add(Text(size, "captionText"));
        global::Avalonia.Controls.Grid.SetColumn(status, 2);
        grid.Children.Add(status);
        Path chevron = Chevron();
        global::Avalonia.Controls.Grid.SetColumn(chevron, 3);
        grid.Children.Add(chevron);
        return grid;
    }

    internal static Border RowFrame(Control content, object context)
    {
        var mask = new Border { Classes = { "outputLayoutMask" }, IsHitTestVisible = false, IsVisible = false };
        var panel = new Panel { Children = { content, mask } };
        var frame = new Border { Classes = { "outputLayoutRow" }, DataContext = context, Child = panel };
        if (context is MemoryCoverageSegmentViewModel { EndFlag: { } flag })
        {
            if (flag.IsPending || flag.IsExpected)
            {
                panel.Children.Insert(0, Outline(flag.IsMismatch ? "NfcWarningAccentStrongBrush" : "NfcMemoryPanelBorderBrush"));
            }
            else
            {
                Resource(frame, Border.BackgroundProperty, flag.IsMismatch ? "NfcWarningSurfaceBrush" : "NfcSurfaceSubtleBrush");
                Resource(frame, Border.BorderBrushProperty, flag.IsMismatch ? "NfcWarningAccentStrongBrush" : "NfcMemoryTpFillBrush");
            }
        }
        return frame;
    }

    internal static void Mask(Border frame, bool masked)
    {
        if (frame.Child is not Panel panel) { return; }
        Border? mask = panel.Children.OfType<Border>().FirstOrDefault(static child => child.Classes.Contains("outputLayoutMask"));
        _ = mask?.IsVisible = masked;
        if (panel.Children.LastOrDefault() is TextBlock label)
        {
            Resource(label, TextBlock.ForegroundProperty, masked ? "NfcTextStrongBrush" :
                ((MemoryCoverageSegmentViewModel)frame.DataContext!).FillLabelForegroundResourceKey);
            label.Opacity = masked ? 0.72 : 1;
        }
    }

    internal static Border Block(OutputLayoutPanel owner, MemoryCoverageSegmentViewModel segment)
    {
        // Supporting regions keep their place on the scale but stay blank.
        var block = new Border { DataContext = segment, Height = 34, IsHitTestVisible = segment.ContentRole != MemoryContentRole.Unmapped };
        if (!segment.IsPrimaryContent) { return block; }
        Control paint = Fill(owner, segment);
        paint.Height = double.NaN;
        var content = new Panel { Children = { paint } };
        content.Children.Add(new Border { Classes = { "outputLayoutMask" }, IsHitTestVisible = false, IsVisible = false });
        if (segment.ContentRole != MemoryContentRole.Unmapped && OutputLayoutPanelRow.GroupFor(segment) != OutputLayoutGroupKind.NotWritten)
        {
            TextBlock label = FillLabel(segment.DisplayTitle, "bodyEmphasisText", segment.FillLabelForegroundResourceKey);
            label.TextWrapping = TextWrapping.NoWrap;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(label);
        }
        block.Classes.Add("outputLayoutBlock");
        block.Child = content;
        block.ClipToBounds = false;
        return block;
    }

    internal static Control Fill(OutputLayoutPanel owner, MemoryCoverageSegmentViewModel segment)
    {
        if (segment.EndFlag is { } flag)
        {
            var background = new Border { DataContext = segment, IsHitTestVisible = false };
            var paint = new Panel { DataContext = segment, Children = { background } };
            if (flag.IsPending || flag.IsExpected)
            {
                paint.Children.Add(Outline(flag.IsMismatch ? "NfcWarningAccentStrongBrush" : "NfcMemoryPanelBorderBrush"));
            }
            else
            {
                Resource(background, Border.BackgroundProperty, flag.IsMismatch ? "NfcWarningSurfaceBrush" : "NfcMemoryTpFillBrush");
                var strip = new Border { VerticalAlignment = VerticalAlignment.Bottom };
                Resource(strip, Layoutable.HeightProperty, "NfcSpace4");
                Resource(strip, Border.BackgroundProperty, flag.IsMismatch ? "NfcWarningAccentStrongBrush" : "NfcMemoryTpBackupFillBrush");
                paint.Children.Add(strip);
            }
            return paint;
        }
        if (segment.ContentRole == MemoryContentRole.Unmapped)
        {
            var hatch = new Border { DataContext = segment, IsHitTestVisible = false };
            Resource(hatch, Border.BackgroundProperty, "KeptDiagonalStripeBrush");
            return new Panel { IsHitTestVisible = false, Children = { new Border { Classes = { "memoryCoverageFill" }, IsHitTestVisible = false }, hatch } };
        }
        if (OutputLayoutPanelRow.GroupFor(segment) == OutputLayoutGroupKind.NotWritten)
        {
            return new Border { Classes = { "memoryCoverageFill" }, DataContext = segment, IsHitTestVisible = false };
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

    internal static global::Avalonia.Controls.Shapes.Rectangle Outline(string brush)
    {
        var outline = new global::Avalonia.Controls.Shapes.Rectangle { IsHitTestVisible = false, StrokeThickness = 2, StrokeDashArray = [3, 3] };
        Resource(outline, global::Avalonia.Controls.Shapes.Shape.StrokeProperty, brush);
        return outline;
    }

    internal static Border Swatch(OutputLayoutPanel owner, MemoryCoverageSegmentViewModel segment)
    {
        var parts = new ProportionalStackPanel { IsHitTestVisible = false };
        FillParts(owner, parts, segment.Parts);
        return new Border
        {
            Width = 10,
            Height = 10,
            VerticalAlignment = VerticalAlignment.Center,
            ClipToBounds = true,
            Child = parts,
        };
    }

    internal static void FillParts(OutputLayoutPanel owner, ProportionalStackPanel parts,
        IEnumerable<MemoryCoverageSegmentViewModel> segments)
    {
        foreach (MemoryCoverageSegmentViewModel part in segments)
        {
            Control fill = Fill(owner, part);
            fill.Height = double.NaN;
            ProportionalStackPanel.SetWeight(fill, (part.RangeEndExclusive - part.RangeStart) ?? part.BarWidth);
            parts.Children.Add(fill);
        }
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
