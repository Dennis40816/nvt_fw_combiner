using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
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

        ContentControl toastHost = host.Window.FindControl<ContentControl>("ReportToastHost")!;
        // The entrance fades in on the real clock, so record every value: a frame read before it starts is still empty.
        List<double> opacities = [];
        toastHost.PropertyChanged += (_, args) =>
        {
            if (args.Property == Visual.OpacityProperty) { opacities.Add(toastHost.Opacity); }
        };
        shell.Reports.NotifyReportSaved("saved-report.json");
        await SettleAsync(host, toastHost, opacities);

        Control modalHost = host.Window.FindControl<ContentControl>("ReportModalHost")!;
        Border surface = Assert.Single(toastHost.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("toastSurface"));
        Assert.True(surface.IsEffectivelyVisible);
        // The centre of a whole pixel on the 2 DIP left frame, at mid-height, inside the area the report window covers.
        Point edge = surface.TranslatePoint(new Point(0, surface.Bounds.Height / 2), host.Window)!.Value;
        double scale = host.Window.RenderScaling;
        Point frame = new((Math.Ceiling(edge.X * scale) + 0.5) / scale, edge.Y);
        Assert.True(host.Bounds(modalHost).Contains(frame));
        Assert.True(host.Window.TryFindResource("NfcToolAccentBorderStrongBrush", host.Window.ActualThemeVariant, out object? brush));
        Color expected = Assert.IsType<ISolidColorBrush>(brush, exactMatch: false).Color;

        // Save the frame before the check, so a failing run still shows what the user would see.
        SaveFrame(host.Window, $"report-toast-above-window-{(dark ? "dark" : "light")}");
        Color actual = IssueListRenderTests.ReadPixel(host.Window, frame);
        Assert.True(Close(expected, actual), $"Toast frame pixel {actual} is not the frame colour {expected}; the report window covers the toast.");
        Assert.False(toastHost.IsHitTestVisible);
    }

    /// <summary>Only a toast with a hidden detail takes the pointer, so that its tooltip can be read.</summary>
    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("synthetic/report.json")]
    public async Task ToastTakesThePointerOnlyWhenItCarriesADiagnostic(string? diagnostic)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-toast-tooltip");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        ContentControl toastHost = host.Window.FindControl<ContentControl>("ReportToastHost")!;
        List<double> opacities = [];
        toastHost.PropertyChanged += (_, args) =>
        {
            if (args.Property == Visual.OpacityProperty) { opacities.Add(toastHost.Opacity); }
        };

        host.Shell.Reports.SetShellToast("Synthetic title", "Synthetic detail", reportLoadFailureReason: null, diagnostic);
        await SettleAsync(host, toastHost, opacities);

        Border surface = Assert.Single(toastHost.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("toastSurface"));
        Point centre = surface.TranslatePoint(new Point(surface.Bounds.Width / 2, surface.Bounds.Height / 2), host.Window)!.Value;
        Visual? hit = host.Window.InputHitTest(centre) as Visual;
        Assert.Equal(diagnostic is not null, (hit is not null && surface.IsVisualAncestorOf(hit)) || ReferenceEquals(hit, surface));
        if (diagnostic is null) { return; }

        host.Window.MouseMove(centre);
        for (int attempt = 0; attempt < 40 && !ToolTip.GetIsOpen(surface); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
            host.Render();
        }

        Assert.True(ToolTip.GetIsOpen(surface));
        Assert.Equal(diagnostic, ToolTip.GetTip(surface));
    }

    private static async Task SettleAsync(MergeOutputLayoutTestHost host, ContentControl toastHost, List<double> opacities)
    {
        // Only the drawing order is under test: stop the hold so that a slow runner cannot reach the fade-out.
        var hold = (DispatcherTimer)host.Window.GetType()
            .GetField("_reportToastHoldTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(host.Window)!;
        hold.Stop();
        TranslateTransform slide = Assert.IsType<TranslateTransform>(toastHost.RenderTransform);
        for (int attempt = 0; attempt < 40 && !(opacities.Any(value => value < 1) && slide.Y == 0 && toastHost.Opacity == 1); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Contains(opacities, value => value < 1);
        Assert.Equal(0, slide.Y);
        Assert.Equal(1, toastHost.Opacity);
        host.Render();
    }

    private static void SaveFrame(Window window, string name)
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        _ = Directory.CreateDirectory(directory);
        // A fresh frame: the last frame of the render loop can still predate the toast.
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.SavePng(Path.Combine(directory, name + ".png"));
    }

    private static bool Close(Color expected, Color actual)
    {
        const int tolerance = 2;
        return Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance;
    }
}
