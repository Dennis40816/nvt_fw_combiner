using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Writes how one text line is drawn, so two capture runs can be compared by their facts.</summary>
internal static class TextDiagnostic
{
    private static readonly StringBuilder Probes = new();
    private static int probeCount;
    private static bool probedOnce;

    /// <summary>Runs <see cref="Probe"/> for the first call in the process only.</summary>
    internal static void ProbeOnce(string label, string? directory)
    {
        if (probedOnce) { return; }
        probedOnce = true;
        Probe(label, directory);
    }

    /// <summary>Draws a small detached text sample and notes its PNG hash, with the process state at that moment.</summary>
    internal static void Probe(string label, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        var sample = new Border
        {
            Background = Brushes.White,
            Padding = new Thickness(10),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "A Code · Will replace", FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)) },
                    new TextBlock { Text = "A Code · Will replace", FontFamily = new FontFamily("Segoe UI, fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC"), FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)) },
                },
            },
        };
        sample.Measure(new Size(240, 60));
        sample.Arrange(new Rect(0, 0, 240, 60));
        using var bitmap = new RenderTargetBitmap(new PixelSize(240, 60), new Vector(96, 96));
        bitmap.Render(sample);
        using var stream = new MemoryStream();
        bitmap.SavePng(stream);
        byte[] bytes = stream.ToArray();
        File.WriteAllBytes(Path.Combine(directory, $"nt51929-diag-probe-{label}.png"), bytes);
        double age = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds;
        probeCount++;
        _ = Probes.AppendLine(CultureInfo.InvariantCulture, $"probe {probeCount} '{label}' sha256 {Convert.ToHexString(SHA256.HashData(bytes))[..16]} process-age-s {age:F1} assemblies {AppDomain.CurrentDomain.GetAssemblies().Length}");
    }

    internal static void Write(MainWindow window, string contains, string path)
    {
        var report = new StringBuilder();
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"os {Environment.OSVersion} uptime-ms {Environment.TickCount64}");
        _ = report.AppendLine(CultureInfo.InvariantCulture, $"system fonts {FontManager.Current.SystemFonts.Count} default {FontManager.Current.DefaultFontFamily.Name}");
        _ = report.Append(Probes);
        DescribeFontFile(report);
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

    private static void DescribeFontFile(StringBuilder report)
    {
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
        if (File.Exists(file))
        {
            var info = new FileInfo(file);
            _ = report.AppendLine(CultureInfo.InvariantCulture, $"segoeui.ttf version {FileVersionInfo.GetVersionInfo(file).FileVersion} bytes {info.Length} written {info.LastWriteTimeUtc:O}");
        }
        else
        {
            _ = report.AppendLine("segoeui.ttf not found");
        }
        foreach (string service in new[] { "FontCache", "FontCache3.0.0.0" })
        {
            try
            {
                using Process? query = Process.Start(new ProcessStartInfo("sc.exe", $"query {service}") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
                string output = query is null ? "no process" : query.StandardOutput.ReadToEnd();
                _ = query?.WaitForExit(5000);
                _ = report.AppendLine(CultureInfo.InvariantCulture, $"service {service}: {string.Join(" | ", output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(line => line.StartsWith("STATE", StringComparison.Ordinal) || line.StartsWith("[SC]", StringComparison.Ordinal)))}");
            }
            catch (InvalidOperationException error)
            {
                _ = report.AppendLine(CultureInfo.InvariantCulture, $"service {service}: {error.GetType().Name}");
            }
        }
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
