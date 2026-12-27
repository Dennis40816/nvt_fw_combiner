using Avalonia.Controls;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Actual Message Center list and navigation regressions.</summary>
public sealed partial class RunReportsListTests
{
    /// <summary>First import stays reachable and navigation uses the complete rail.</summary>
    [AvaloniaTheory]
    [InlineData(1635, 962, false, false)]
    [InlineData(1024, 768, true, true)]
    [InlineData(1440, 900, false, false)]
    [InlineData(1440, 900, true, false)]
    [InlineData(980, 640, false, false)]
    [InlineData(980, 640, true, true)]
    public async Task RunReportsShowsDirectListAndFullWidthNavigation(int width, int height, bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("run-reports-list");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        window.Width = width;
        window.Height = height;
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            if (chinese)
            {
                shell.SelectedLanguage = "Traditional Chinese";
            }
            shell.MessageCenter.OpenCommand.Execute(null);
            shell.MessageCenter.ShowRunReportsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Button load = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                b => b.Name == "LoadRunReportButton" && b.IsEffectivelyVisible && b.IsEnabled);
            Assert.Contains(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "RunReportsTableSurface" && b.IsEffectivelyVisible);
            foreach (Avalonia.Controls.Primitives.ToggleButton button in window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Where(b => b.Classes.Contains("messageCenterNavigationItem")))
            {
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Stretch, button.HorizontalAlignment);
            }
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("messageCenterReportCard"));
            string? visualInput = Environment.GetEnvironmentVariable("NFC_REPORT_VISUAL_INPUT");
            shell.Reports.LoadReportJson(string.IsNullOrWhiteSpace(visualInput)
                ? ReportJsonSamples.Succeeded(icId: "NT51929", startedAtUtc: "2026-09-06T01:54:46Z")
                : File.ReadAllText(visualInput), "control.json");
            Render();
            Grid headers = window.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "ReportColumnHeaders");
            foreach (Avalonia.Controls.Primitives.ToggleButton navigation in window.GetVisualDescendants()
                .OfType<Avalonia.Controls.Primitives.ToggleButton>().Where(button => button.Classes.Contains("messageCenterNavigationItem")))
            {
                TextBlock label = navigation.GetVisualDescendants().OfType<TextBlock>().Single();
                Assert.Equal(FontWeight.Bold, label.FontWeight);
                double textCenter = label.TranslatePoint(new Point(0, label.TextLayout.Height / 2), navigation)!.Value.Y;
                global::Avalonia.Controls.Shapes.Path icon = navigation.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>().Single();
                double iconCenter = icon.TranslatePoint(new Point(0, icon.Bounds.Height / 2), navigation)!.Value.Y;
                Assert.InRange(Math.Abs(textCenter - (navigation.Bounds.Height / 2)), 0, 1);
                Assert.InRange(Math.Abs(iconCenter - (navigation.Bounds.Height / 2)), 0, 1);
            }
            TextBlock title = window.GetVisualDescendants().OfType<TextBlock>().Single(text =>
                text.Classes.Contains("pageTitle") && text.IsEffectivelyVisible && text.Text == shell.Text.RunReportsLabel);
            Border surface = window.GetVisualDescendants().OfType<Border>().Single(border =>
                border.Name == "RunReportsTableSurface" && border.IsEffectivelyVisible);
            Assert.Equal(shell.Reports.ReportHistoryStorageSummary, ToolTip.GetTip(title));
            Assert.Equal(title.TranslatePoint(default, window)!.Value.X, surface.TranslatePoint(default, window)!.Value.X, 0.5);
            Assert.Equal(40, Assert.IsType<Border>(headers.Parent).Bounds.Height);
            Assert.Equal(new Thickness(1), surface.BorderThickness);
            if (width == 1440)
            {
                Assert.Equal(132, load.Bounds.Width, 0.5);
                Assert.Equal(new Size(16, 16), Assert.Single(load.GetVisualDescendants().OfType<ShapePath>()).Bounds.Size);
                Assert.InRange(surface.TranslatePoint(default, window)!.Value.Y, 152, 154);
                Assert.InRange(surface.Bounds.Width, 1029, 1031);
            }
            Button row = window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("reportListRow") && button.IsEffectivelyVisible);
            Assert.Equal(48, row.Bounds.Height);
            Border dot = Assert.Single(row.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("activityDot"));
            Assert.Equal(new Size(8, 8), dot.Bounds.Size);
            ReportTableText[] cells = [.. row.GetVisualDescendants().OfType<ReportTableText>()];
            ReportTableText[] labels = [.. headers.Children.OfType<ReportTableText>()];
            Assert.Equal(5, cells.Length);
            Assert.Equal(5, labels.Length);
            double[] referenceColumns = [370, 586, 722, 938, 1090];
            for (int i = 0; i < cells.Length; i++)
            {
                Assert.Equal(FontWeight.Bold, labels[i].FontWeight);
                var headerTypeface = new Typeface(labels[i].FontFamily, labels[i].FontStyle, labels[i].FontWeight);
                Assert.Equal("Inter", headerTypeface.GlyphTypeface.FamilyName);
                Assert.Equal(i == 3 ? FontWeight.Bold : FontWeight.Normal, cells[i].FontWeight);
                Assert.Equal(TextAlignment.Start, cells[i].TextAlignment);
                Control column = i == 3 ? dot : cells[i];
                double left = column.TranslatePoint(default, window)!.Value.X;
                double headerLeft = labels[i].TranslatePoint(default, window)!.Value.X;
                Assert.InRange(Math.Abs(left - headerLeft), 0, 1);
                if (width == 1440)
                {
                    Assert.InRange(Math.Abs(left - referenceColumns[i]), 0, 2);
                }
                Assert.DoesNotContain(labels[i].TextLayout.TextLines, line => line.HasCollapsed);
                Assert.DoesNotContain(cells[i].TextLayout.TextLines, line => line.HasCollapsed);
                Assert.InRange(cells[i].Bounds.Width, 0, 280);
            }
            Assert.Equal("NT51929", cells[1].Text);
            Assert.Equal("Standard Merge", cells[2].Text);
            Assert.Equal("0", cells[4].Text);
            Assert.True(window.TryFindResource("NfcTextMutedBrush", window.ActualThemeVariant, out object? muted));
            Assert.Equal(muted, cells[4].Foreground);
            Assert.DoesNotContain(row.GetVisualDescendants().OfType<Border>(), border => border.BorderThickness.Left > 0);
            string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
            if (!string.IsNullOrWhiteSpace(directory))
            {
                _ = Directory.CreateDirectory(directory);
                using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
                Assert.NotNull(frame);
                frame.SavePng(Path.Combine(directory, $"run-reports-{width}-{height}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}.png"));
            }
            ReportHistoryEntryViewModel entry = Assert.Single(shell.Reports.ReportHistoryEntries);
            _ = row.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            await shell.Reports.OpenReportHistoryEntryAsyncCommand.ExecutionTask!;
            Assert.Equal(entry.ReportJson, shell.Reports.LoadedReportJson);
            Assert.True(shell.Reports.IsReportModalOpen);
            shell.MessageCenter.OpenRunReportsCommand.Execute(null);
            Render();
            Assert.True(shell.MessageCenter.IsRunReportsSelected);
            Assert.True(shell.MessageCenter.IsOpen);
            Assert.False(shell.Reports.IsReportModalOpen);
            Assert.True(row.IsFocused);
            Assert.DoesNotContain(":focus-visible", row.Classes);
            Button trash = window.GetVisualDescendants().OfType<Button>().Single(button =>
                button.IsEffectivelyVisible && ReferenceEquals(button.DataContext, entry) && button.Classes.Contains("danger"));
            _ = trash.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            Render();
            Assert.Same(entry, shell.Reports.PendingHistoryDeletion);
            shell.Reports.CancelReportHistoryDeletionCommand.Execute(null);
            Render();
            Assert.True(trash.IsFocused);
            Assert.Contains(":focus-visible", trash.Classes);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            shell.Reports.ConfirmReportHistoryDeletionCommand.Execute(null);
            Render();
            Assert.Empty(shell.Reports.ReportHistoryEntries);
            Assert.True(window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "LoadRunReportButton").IsFocused);
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Only the Message Center shortens a blocked run. The row name and separate history retain the details.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MessageCenterFailedResultKeepsCountAndAccessibleStatus(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("message-center-failed-result");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1440, 900, chinese: chinese);
        ReportPresentationViewModel reports = host.Shell.Reports;
        reports.LoadReportJson(ReportInputFeedbackTests.Json(ReportInputFeedbackTests.Report(
            [new("INPUT", "Missing input", "run", "error"), new("OUTPUT", "Missing output", "run", "error")])), "failed.json");
        ReportHistoryEntryViewModel entry = Assert.Single(reports.ReportHistoryEntries);
        Assert.Equal(host.Shell.Text.FormatInvariant("ReportStatusBlocked", 2), entry.Status);
        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        host.Render();
        Button row = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            button => button.IsEffectivelyVisible && button.Classes.Contains("reportListRow"));
        ReportTableText[] cells = [.. row.GetVisualDescendants().OfType<ReportTableText>()];
        Assert.Equal(chinese ? "失敗" : "Failed", cells[3].Text);
        Assert.Equal("2", cells[4].Text);
        Assert.Contains(entry.Status, AutomationProperties.GetName(row), StringComparison.Ordinal);

        host.Shell.MessageCenter.CloseCommand.Execute(null);
        reports.ShowReportHistoryCommand.Execute(null);
        host.Render();
        ReportTableText historyResult = Assert.Single(host.Window.GetVisualDescendants().OfType<ReportTableText>(),
            cell => cell.IsEffectivelyVisible && cell.Classes.Contains("activityStatus"));
        Assert.Equal(entry.Status, historyResult.Text);
    }

    /// <summary>A warning-only report result keeps a visible hue in both themes instead of reading as body text.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunReportWarningResultKeepsAVisibleHue(bool dark)
    {
        using var workspace = TempWorkspace.Create("run-report-warning");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        window.Width = 1440;
        window.Height = 900;
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            shell.Reports.LoadReportJson(ReportJsonSamples.CtrlRamWarning(), "warning.json");
            shell.MessageCenter.OpenRunReportsCommand.Execute(null);
            Render();
            RunReportsTable table = window.GetVisualDescendants().OfType<RunReportsTable>().Single();
            MergeOutputLayoutTestHost.Capture(window, $"run-reports-warning-{(dark ? "dark" : "light")}", Render);
            Grid result = Assert.Single(table.GetVisualDescendants().OfType<Grid>(), grid =>
                grid.Classes.Contains("activitySeverity") && grid.Classes.Contains("warning"));
            Color text = Assert.IsType<ISolidColorBrush>(
                result.GetVisualDescendants().OfType<ReportTableText>().Single().Foreground, exactMatch: false).Color;
            Border dot = Assert.Single(result.Children.OfType<Border>());
            Assert.Equal(text, Assert.IsType<ISolidColorBrush>(dot.Background, exactMatch: false).Color);
            Button row = Assert.Single(table.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("reportListRow"));
            ReportTableText issues = Assert.Single(row.GetVisualDescendants().OfType<ReportTableText>(), cell => Grid.GetColumn(cell) == 4);
            Assert.Equal("1", issues.Text);
            Assert.True(window.TryFindResource("NfcTextMutedBrush", window.ActualThemeVariant, out object? muted));
            Assert.NotEqual(muted, issues.Foreground);
            // A near-white tint has almost no channel spread and cannot be told apart from body text.
            int spread = Math.Max(text.R, Math.Max(text.G, text.B)) - Math.Min(text.R, Math.Min(text.G, text.B));
            Assert.True(spread >= 128, $"Warning result {text} has channel spread {spread}.");
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Pumps dispatcher jobs before and after the headless render tick.</summary>
    internal static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Bounded history scrolls inside the compact modal and returns to the same list position.</summary>
    [AvaloniaFact]
    public async Task CompactHistoryRetainsScrollAcrossDetail()
    {
        using var workspace = TempWorkspace.Create("run-report-scroll");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        window.Width = 980;
        window.Height = 640;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            for (int index = 0; index < 12; index++)
            {
                shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: $"row-{index}"), $"row-{index}.json");
            }
            shell.MessageCenter.OpenRunReportsCommand.Execute(null);
            Render();
            RunReportsTable table = window.GetVisualDescendants().OfType<RunReportsTable>().Single();
            ScrollViewer scroll = table.FindControl<ScrollViewer>("ReportListScroll")!;
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
            Assert.Equal(shell.Text.RunReportsSelectHint, ToolTip.GetTip(table));
            Point tableEnd = table.TranslatePoint(new Point(table.Bounds.Width, table.Bounds.Height), window)!.Value;
            Assert.InRange(tableEnd.X, 0, 980);
            Assert.InRange(tableEnd.Y, 0, 640);
            scroll.Offset = new Vector(0, 148);
            Render();
            ReportHistoryEntryViewModel entry = shell.Reports.RunReportEntries[3];
            Button row = table.GetVisualDescendants().OfType<Button>().Single(button =>
                button.Classes.Contains("reportListRow") && ReferenceEquals(button.DataContext, entry));
            Grid headers = table.FindControl<Grid>("ReportColumnHeaders")!;
            ReportTableText issuesHeader = Assert.Single(headers.Children.OfType<ReportTableText>(), cell => Grid.GetColumn(cell) == 4);
            ReportTableText issues = Assert.Single(row.GetVisualDescendants().OfType<ReportTableText>(), cell => Grid.GetColumn(cell) == 4);
            Assert.Equal(issuesHeader.TranslatePoint(default, table)!.Value.X, issues.TranslatePoint(default, table)!.Value.X, 1.0);
            _ = row.Focus(NavigationMethod.Tab);
            Render();
            Vector before = scroll.Offset;
            IReadOnlyList<ReportHistoryEntryViewModel> entriesBefore = shell.Reports.RunReportEntries;
            await shell.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(entry);
            Render();
            Assert.Same(entriesBefore, shell.Reports.RunReportEntries);
            Assert.Equal(before, scroll.Offset);
            shell.MessageCenter.OpenRunReportsCommand.Execute(null);
            Render();
            Assert.Equal(before, scroll.Offset);
            Assert.True(row.IsFocused);
            Assert.Contains(":focus-visible", row.Classes);
            Button trash = table.GetVisualDescendants().OfType<Button>().Single(button =>
                button.Classes.Contains("danger") && ReferenceEquals(button.DataContext, entry));
            _ = trash.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            Render();
            Assert.Same(entry, shell.Reports.PendingHistoryDeletion);
            shell.Reports.ConfirmReportHistoryDeletionCommand.Execute(null);
            Render();
            Assert.Equal(11, shell.Reports.ReportHistoryCount);
            Button remaining = Assert.IsType<Button>(window.FocusManager!.GetFocusedElement());
            Assert.Contains("reportListRow", remaining.Classes);
            Assert.NotSame(entry, remaining.DataContext);
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Dates sort by execution time, not import order; missing metadata stays unknown.</summary>
    [Fact]
    public void RunReportsUsesDeclaredMetadataAndExecutionOrdering()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(icId: "NT51929", startedAtUtc: "2026-09-06T01:54:46Z"), "NT99999.json");
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(icId: "NT51927", startedAtUtc: "2026-09-05T01:54:46Z"), "new-import.json");
        Assert.Equal("NT51929", shell.Reports.RunReportEntries[0].Ic);
        Assert.Equal("0", shell.Reports.RunReportEntries[0].Issues);
        Assert.True(shell.Reports.RunReportEntries[0].IsSuccess);
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(icId: "", experienceId: "", modeId: "", compositionKind: "", startedAtUtc: ""), "NT51929-standard-merge.json");
        Assert.Equal("—", shell.Reports.ReportHistoryEntries[0].Ic);
        Assert.Equal("—", shell.Reports.ReportHistoryEntries[0].RunType);
        Assert.Equal("—", shell.Reports.ReportHistoryEntries[0].RunDate);
    }

    /// <summary>The actual renderer, not character count, controls overflow tooltip availability.</summary>
    [AvaloniaFact]
    public void ReportCellTooltipAppearsOnlyForRenderedOverflow()
    {
        var cell = new ReportTableText { Text = "Long report type that cannot fit", Width = 70 };
        var window = new Window { Width = 400, Height = 180, Content = cell };
        window.Show();
        try
        {
            Render();
            Assert.Equal(cell.Text, ToolTip.GetTip(cell));
            cell.Width = 350;
            Render();
            Assert.Null(ToolTip.GetTip(cell));
            cell.Text = "短";
            cell.Width = 70;
            Render();
            Assert.Null(ToolTip.GetTip(cell));
        }
        finally { window.Close(); }
    }
}
