using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures settled headless windows and saves test frames as PNG.</summary>
/// <remarks>
/// The default PNG options produce the same bytes as the obsolete <c>Save(string, int?)</c> and
/// <c>Save(Stream, int?)</c> overloads, which use these options in Avalonia 12.1.
/// </remarks>
internal static class PngCaptureExtensions
{
    internal static async Task<Bitmap> CaptureSettledFrameAsync(this MainWindow window, string name)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            string? pending = null;
            foreach (Control control in window.GetSelfAndVisualDescendants().OfType<Control>()
                .Where(control => control.IsEffectivelyVisible))
            {
                if (!control.IsMeasureValid || !control.IsArrangeValid)
                {
                    pending = $"layout is invalid for {control.GetType().Name}#{control.Name} (measure={control.IsMeasureValid}, arrange={control.IsArrangeValid})";
                    break;
                }
                // Fluent animates the Expander chevron's angle, and the lifted layout card its scale in a transform group, on the transform itself.
                if (TransformIsAnimating(control.RenderTransform) ||
                    control.IsAnimating(Visual.RenderTransformProperty) || control.IsAnimating(Visual.OpacityProperty) ||
                    control.Transitions?.OfType<TransitionBase>().Any(transition =>
                        transition.Property is { } property && control.IsAnimating(property)) == true)
                {
                    pending = $"animation is active for {control.GetType().Name}#{control.Name} (transform={control.RenderTransform?.Value}, opacity={control.Opacity})";
                    break;
                }
            }
            if (pending is null)
            {
                // Render the whole window on a fresh surface, independent of earlier dirty regions.
                return new DesktopScreenshotCapture().Render(window);
            }
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10),
                $"Capture '{name}' did not settle within 10 seconds: {pending}");
            await Task.Delay(16, TestContext.Current.CancellationToken);
        }
    }

    private static bool TransformIsAnimating(ITransform? transform)
    {
        return transform switch
        {
            RotateTransform rotation => rotation.IsAnimating(RotateTransform.AngleProperty),
            ScaleTransform scale => scale.IsAnimating(ScaleTransform.ScaleXProperty) || scale.IsAnimating(ScaleTransform.ScaleYProperty),
            TransformGroup group => group.Children.Any(TransformIsAnimating),
            _ => false,
        };
    }

    internal static void SavePng(this Bitmap bitmap, string fileName)
    {
        bitmap.Save(fileName, PngBitmapEncoderOptions.Default);
    }

    internal static void SavePng(this Bitmap bitmap, Stream stream)
    {
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
    }
}
