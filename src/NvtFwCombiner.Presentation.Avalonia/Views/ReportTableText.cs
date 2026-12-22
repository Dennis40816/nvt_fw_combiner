using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Layout;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Single-line report cell; its tooltip holds the longer wording of a short label, or the elided text.</summary>
public sealed class ReportTableText : TextBlock
{
    /// <summary>Defines <see cref="FullText"/>.</summary>
    public static readonly StyledProperty<string?> FullTextProperty =
        AvaloniaProperty.Register<ReportTableText, string?>(nameof(FullText));

    /// <summary>Longer wording of a cell that shows a short label.</summary>
    public string? FullText
    {
        get => GetValue(FullTextProperty);
        set => SetValue(FullTextProperty, value);
    }

    /// <summary>Initializes bounded centered text and its tooltip.</summary>
    public ReportTableText()
    {
        TextTrimming = TextTrimming.CharacterEllipsis;
        TextWrapping = TextWrapping.NoWrap;
        TextAlignment = TextAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        LayoutUpdated += (_, _) =>
        {
            string? tip = FullText ?? (TextLayout.TextLines.Any(line => line.HasCollapsed) ? Text : null);
            if (!Equals(ToolTip.GetTip(this), tip))
            {
                ToolTip.SetTip(this, tip);
            }
        };
    }
}
