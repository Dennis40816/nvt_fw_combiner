using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>
/// Rasterizes the Segoe UI glyphs of the output layout once, off screen, before the first captured screen.
/// </summary>
/// <remarks>
/// On a freshly started CI machine the first DirectWrite rasterization of the capital A at 13 px comes out two
/// pixels different from every later one. The visual baseline job compares two runs, and the first run is the
/// one that meets the cold machine. The first sample draws that glyph, so the screens that are compared always
/// see the settled result. The sample is never saved or compared.
/// </remarks>
internal static class GlyphRasterPrimer
{
    private static readonly Lock Gate = new();
    private static bool primed;

    internal static void EnsurePrimed()
    {
        lock (Gate)
        {
            if (primed) { return; }
            primed = true;
            var sample = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(10),
                Child = new TextBlock
                {
                    Text = "A Code · Will replace",
                    FontFamily = new FontFamily("Segoe UI, fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC"),
                    FontSize = 13,
                    Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                },
            };
            sample.Measure(new Size(240, 60));
            sample.Arrange(new Rect(0, 0, 240, 60));
            using var bitmap = new RenderTargetBitmap(new PixelSize(240, 60), new Vector(96, 96));
            bitmap.Render(sample);
        }
    }
}
