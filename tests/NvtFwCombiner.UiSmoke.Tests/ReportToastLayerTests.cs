using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The passive report toast is drawn above the report window (BUG-20261130-report-toast-behind-modal).</summary>
public sealed class ReportToastLayerTests
{
    /// <summary>A report saved from the open report window shows its toast on top of that window, in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedReportToastIsDrawnAboveTheOpenReportWindow(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-toast-above-window");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        MainWindowViewModel shell = host.Shell;
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "toast-above-report"), "report.json");
        shell.Reports.ShowReportCommand.Execute(null);
        Assert.True(shell.Reports.IsReportModalOpen);
        host.Render();

        shell.Reports.NotifyReportSaved("saved-report.json");
        ContentControl toastHost = host.Window.FindControl<ContentControl>("ReportToastHost")!;
        await SettleAsync(host, toastHost);

        Control modalHost = host.Window.FindControl<ContentControl>("ReportModalHost")!;
        Border surface = Assert.Single(toastHost.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("toastSurface"));
        Assert.True(surface.IsEffectivelyVisible);
        // A point on the toast frame, inside the area the report window covers.
        Point frame = surface.TranslatePoint(new Point(1, surface.Bounds.Height / 2), host.Window)!.Value;
        Assert.True(host.Bounds(modalHost).Contains(frame));
        Assert.True(host.Window.TryFindResource("NfcAccentBorderStrongBrush", host.Window.ActualThemeVariant, out object? brush));
        Color expected = Assert.IsType<ISolidColorBrush>(brush, exactMatch: false).Color;

        // Capture before the check, so a failing run still shows what the user would see.
        host.Capture($"report-toast-above-window-{(dark ? "dark" : "light")}");
        Color actual = IssueListRenderTests.ReadPixel(host.Window, frame);

        Assert.True(Close(expected, actual), $"Toast frame pixel {actual} is not the frame colour {expected}; the report window covers the toast.");
        Assert.False(toastHost.IsHitTestVisible);
    }

    private static async Task SettleAsync(MergeOutputLayoutTestHost host, ContentControl toastHost)
    {
        // Only the drawing order is under test: stop the hold so that a slow runner cannot reach the fade-out.
        var hold = (DispatcherTimer)host.Window.GetType()
            .GetField("_reportToastHoldTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(host.Window)!;
        hold.Stop();
        TranslateTransform slide = Assert.IsType<TranslateTransform>(toastHost.RenderTransform);
        for (int attempt = 0; attempt < 40 && !(slide.Y == 0 && toastHost.Opacity == 1); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal(0, slide.Y);
        Assert.Equal(1, toastHost.Opacity);
        host.Render();
    }

    private static bool Close(Color expected, Color actual)
    {
        return Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2;
    }
}
