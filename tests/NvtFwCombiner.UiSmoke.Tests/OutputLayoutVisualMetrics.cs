using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Animation;
using Avalonia.Controls.Documents;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Opt-in measurements of realized production controls, including real pointer and keyboard states.</summary>
internal static class OutputLayoutVisualMetrics
{
    internal static void Write(OutputLayoutPanel panel, string directory, string name)
    {
        var controls = panel.GetVisualDescendants().OfType<Control>().Prepend(panel)
            .Where(control => control.IsEffectivelyVisible).Select(control => new
            {
                Type = control.GetType().Name,
                control.Name,
                Id = AutomationProperties.GetAutomationId(control),
                Classes = string.Join(" ", control.Classes),
                Owner = control.GetVisualAncestors().OfType<Control>().Select(AutomationProperties.GetAutomationId).FirstOrDefault(id => id is not null),
                Background = control is Border bg ? bg.Background?.ToString() : control is TemplatedControl cbg ? cbg.Background?.ToString() : null,
                Foreground = control is TextBlock fg ? fg.Foreground?.ToString() : control is TemplatedControl cfg ? cfg.Foreground?.ToString() : null,
                BorderBrush = control is Border edge ? edge.BorderBrush?.ToString() : null,
                Bounds = control.Bounds.ToString(),
                Position = control.TranslatePoint(default, panel)?.ToString(),
                Margin = control.Margin.ToString(),
                control.MinHeight,
                control.MinWidth,
                control.Opacity,
                control.ClipToBounds,
                control.IsEnabled,
                control.IsPointerOver,
                control.IsFocused,
                control.Focusable,
                StrokeThickness = control is global::Avalonia.Controls.Shapes.Shape shape ? shape.StrokeThickness : (double?)null,
                Stroke = control is global::Avalonia.Controls.Shapes.Shape stroke ? stroke.Stroke?.ToString() : null,
                Inlines = control is TextBlock inline && inline.Inlines is { } runs ? string.Join(" | ", runs.OfType<Run>().Select(run => run.Text + ":" + run.FontWeight)) : null,
                Transitions = control.Transitions is { } transitions ? string.Join(",", transitions.Select(transition => transition switch
                {
                    DoubleTransition opacity => "Opacity:" + opacity.Duration.TotalMilliseconds,
                    BrushTransition brush => "Brush:" + brush.Duration.TotalMilliseconds,
                    _ => transition.GetType().Name,
                })) : null,
                Padding = control is Border border ? border.Padding.ToString() : control is TemplatedControl tc ? tc.Padding.ToString() : control is TextBlock text ? text.Padding.ToString() : null,
                CornerRadius = control is Border b ? b.CornerRadius.ToString() : control is TemplatedControl c ? c.CornerRadius.ToString() : null,
                BorderThickness = control is Border bd ? bd.BorderThickness.ToString() : control is TemplatedControl ct ? ct.BorderThickness.ToString() : null,
                BoxShadow = control is Border shadow ? shadow.BoxShadow.ToString() : null,
                FontSize = control is TextBlock t ? t.FontSize : control is TemplatedControl templated ? templated.FontSize : (double?)null,
                FontWeight = control is TextBlock weight ? weight.FontWeight.ToString() : control is TemplatedControl tw ? tw.FontWeight.ToString() : null,
                FontFamily = control is TextBlock font ? font.FontFamily.ToString() : control is TemplatedControl tf ? tf.FontFamily.ToString() : null,
                LineHeight = control is TextBlock line && double.IsFinite(line.LineHeight) ? line.LineHeight : (double?)null,
                Text = control is TextBlock label ? label.Text : null,
                Spacing = control is StackPanel stack ? stack.Spacing : (double?)null,
                Columns = control is Grid grid ? grid.ColumnDefinitions.ToString() : null,
                ColumnGap = control is Grid g ? g.ColumnSpacing : (double?)null,
                Transform = control.RenderTransform?.ToString(),
            }).ToArray();
        File.WriteAllText(Path.Combine(directory, name + ".metrics.json"),
            JsonSerializer.Serialize(controls));
    }

    internal static void CaptureStates(MainWindow window, OutputLayoutPanel panel, string directory, string theme, bool dimmed = false)
    {
        string[] kinds = dimmed ? ["Row", "Segment"] : ["Row", "Segment", "Bank"];
        foreach (string kind in kinds)
        {
            Button target = panel.GetVisualDescendants().OfType<Button>().First(button =>
                AutomationProperties.GetAutomationId(button) == (kind == "Bank" ? "OutputLayout.Bank.B" : $"OutputLayout.{kind}.{(dimmed ? 1 : 0)}"));
            Point center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            Snapshot("normal");
            window.MouseMove(center, RawInputModifiers.None); Snapshot("hover");
            window.MouseDown(center, MouseButton.Left); Snapshot("pressed");
            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            window.MouseUp(new Point(1, 1), MouseButton.Left);
            _ = panel.GetVisualDescendants().OfType<Button>().First(button => button != target && button.Focusable).Focus(NavigationMethod.Tab);
            _ = target.Focus(NavigationMethod.Tab); Snapshot("focus");
            target.IsEnabled = false; Snapshot("disabled"); target.IsEnabled = true;
            _ = window.Focus();

            void Snapshot(string state)
            {
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs();
                Write(panel, directory, $"ab951-{theme}-{kind}-{state}{(dimmed ? "-dimmed" : string.Empty)}");
            }
        }
    }
}
