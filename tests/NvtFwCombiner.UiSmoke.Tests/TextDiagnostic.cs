using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Writes how one text line is drawn, so two capture runs can be compared by their facts.</summary>
internal static class TextDiagnostic
{
    internal static void Write(MainWindow window, string contains, string path)
    {
        var report = new StringBuilder();
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"os {Environment.OSVersion} uptime-ms {Environment.TickCount64}");
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"system fonts {FontManager.Current.SystemFonts.Count} default {FontManager.Current.DefaultFontFamily.Name}");
        TextBlock? text = window.GetSelfAndVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(item => item.IsEffectivelyVisible && item.Text is { } value && value.Contains(contains, StringComparison.Ordinal));
        if (text is null)
        {
            _ = report.AppendLine("text block not found");
        }
        else
        {
            Describe(report, window, text);
        }
        File.WriteAllText(path, report.ToString());
    }

    private static void Describe(StringBuilder report, MainWindow window, TextBlock text)
    {
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"text '{text.Text}' family '{text.FontFamily}' size {text.FontSize:R} weight {text.FontWeight} style {text.FontStyle} stretch {text.FontStretch}");
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"bounds {text.Bounds} origin-in-window {text.TranslatePoint(default, window)} desired {text.DesiredSize} layout-rounding {text.UseLayoutRounding}");
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"render-transform {text.RenderTransform?.Value} opacity {text.Opacity} line-height {text.LineHeight} wrapping {text.TextWrapping}");
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"rendering-mode {TextOptions.GetTextRenderingMode(text)} hinting {TextOptions.GetTextHintingMode(text)} edge-mode {RenderOptions.GetEdgeMode(text)}");
        var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        bool found = FontManager.Current.TryGetGlyphTypeface(typeface, out GlyphTypeface? glyphTypeface);
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"glyph typeface found {found} kind {glyphTypeface?.GetType().Name} family '{glyphTypeface?.FamilyName}' weight {glyphTypeface?.Weight} style {glyphTypeface?.Style}");
        if (glyphTypeface is not null)
        {
            _ = report.AppendLine(CultureInfo.InvariantCulture, $"metrics ascent {glyphTypeface.Metrics.Ascent} descent {glyphTypeface.Metrics.Descent} line-gap {glyphTypeface.Metrics.LineGap} design-em {glyphTypeface.Metrics.DesignEmHeight}");
        }
        foreach (Visual ancestor in text.GetVisualAncestors())
        {
            if (ancestor.RenderTransform is not null || ancestor.Opacity != 1 || ancestor.Effect is not null || ancestor.OpacityMask is not null || ancestor.Clip is not null)
            {
                _ = report.AppendLine(CultureInfo.InvariantCulture, $"ancestor {ancestor.GetType().Name} transform {ancestor.RenderTransform?.Value} opacity {ancestor.Opacity} effect {ancestor.Effect?.GetType().Name} mask {ancestor.OpacityMask is not null} clip {ancestor.Clip is not null}");
            }
        }
    }
}
