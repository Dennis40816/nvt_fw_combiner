using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Repeatable current-shell inventory, not native DPI or whole-app visual certification.</summary>
public sealed class ShellScreenInventoryTests
{
    /// <summary>Nonempty filters retain their entries and fit the actual compact and wide shell.</summary>
    [AvaloniaTheory]
    [InlineData(980, 640, false, false)]
    [InlineData(980, 640, true, true)]
    [InlineData(1440, 900, false, true)]
    [InlineData(1440, 900, true, false)]
    public async Task SystemActivityContentFitsAndFilters(int width, int height, bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("session-activity-content");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default)
        { Width = width, Height = height };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            // History readiness does not await startup diagnostics, whose Refresh appends SystemRefreshed.
            await window.StartupWork.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var shell = (MainWindowViewModel)window.DataContext!;
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            shell.SelectedTheme = dark ? "Dark" : "Light";
            string warning = "warning-" + new string('W', 110);
            string error = "error-" + new string('E', 110);
            Record(warning, SystemActivityImportance.Important, SystemActivitySeverity.Warning);
            Record(error, SystemActivityImportance.Important, SystemActivitySeverity.Error);
            Record("debug-warning", SystemActivityImportance.Debug, SystemActivitySeverity.Warning);
            Record("debug-error", SystemActivityImportance.Debug, SystemActivitySeverity.Error);
            MessageCenterViewModel center = shell.MessageCenter;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Button entry = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                item => ReferenceEquals(item.Command, center.OpenCommand));
            TextBlock entryTitle = Assert.Single(entry.GetVisualDescendants().OfType<TextBlock>(),
                item => item.Text == shell.Text.MessageCenterTitle);
            Assert.True(entryTitle.IsEffectivelyVisible);
            Assert.True(entryTitle.TextLayout.WidthIncludingTrailingWhitespace <= entryTitle.Bounds.Width + 1);
            Button settings = Assert.IsType<Button>(window.FindControl<Control>("SettingsUtilityButton"));
            Point entryOrigin = entry.TranslatePoint(default, window)!.Value;
            Point settingsOrigin = settings.TranslatePoint(default, window)!.Value;
            Assert.True(settingsOrigin.X + settings.Bounds.Width <= entryOrigin.X);
            Assert.True(entryOrigin.X + entry.Bounds.Width <= window.Bounds.Width);
            Activate(center.OpenCommand);
            Assert.True(center.IsOpen);
            Activate(center.ShowSystemInformationCommand);
            Activate(center.ShowWarningActivityCommand);
            Assert.Empty(Assert.Single(center.ActivityItems).Detail);
            Assert.True(center.ActivityItems[0].IsWarning);
            await CheckLayoutAsync("warnings");
            ToggleDebugSwitch(window);
            Assert.Equal(["debug-warning", warning], center.ActivityItems.Select(item => item.Detail));
            Activate(center.ShowErrorActivityCommand);
            Assert.Equal(["debug-error", error], center.ActivityItems.Select(item => item.Detail));
            Assert.All(center.ActivityItems, item => Assert.True(item.IsError));
            await CheckLayoutAsync("errors-debug");
            ToggleDebugSwitch(window);
            Assert.Empty(Assert.Single(center.ActivityItems).Detail);
            Assert.True(center.ActivityItems[0].IsError);
            SystemActivityEntry[] entries = [.. services.SystemInformation.Activity];
            Activate(center.ShowRunReportsCommand);
            Activate(center.ShowSystemInformationCommand);
            Assert.Equal(entries, services.SystemInformation.Activity);
            Assert.True(Assert.Single(center.ActivityItems).IsError);

            void Record(string subject, SystemActivityImportance importance, SystemActivitySeverity severity)
            {
                services.SystemInformation.RecordActivity(new SystemActivityDraft(
                    SystemActivityCodes.DiagnosticActivated, importance, SystemActivityCategory.Diagnostics, severity, subject));
            }

            void Activate(System.Windows.Input.ICommand command)
            {
                Dispatcher.UIThread.RunJobs();
                Button button = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                    item => item.IsEffectivelyVisible && ReferenceEquals(item.Command, command));
                Assert.True(button.Focus(NavigationMethod.Tab));
                window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
                window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
                Dispatcher.UIThread.RunJobs();
            }

            async Task CheckLayoutAsync(string state)
            {
                await CaptureAsync(window, $"activity-content-{width}-{state}", dark, chinese, width, height);
                Border rail = Assert.Single(window.GetVisualDescendants().OfType<Border>(), item => item.Name == "MessageCenterNavigationRail");
                foreach (TextBlock label in rail.GetVisualDescendants().OfType<TextBlock>())
                {
                    Assert.True(label.TextLayout.WidthIncludingTrailingWhitespace <= label.Bounds.Width + 1,
                        $"Navigation label {label.Text}: text={label.TextLayout.WidthIncludingTrailingWhitespace}, available={label.Bounds.Width}");
                }
                Grid root = Assert.Single(window.GetVisualDescendants().OfType<Grid>(), item => item.Name == "SystemActivityRoot");
                foreach (Control control in root.GetVisualDescendants().OfType<Control>().Where(item =>
                    item.IsEffectivelyVisible && (item is Button || item is TextBlock)))
                {
                    Point origin = control.TranslatePoint(default, root)!.Value;
                    Assert.True(origin.X >= -1 && origin.X + control.Bounds.Width <= root.Bounds.Width + 1,
                        $"{control.GetType().Name} {(control as TextBlock)?.Text}: x={origin.X}, width={control.Bounds.Width}, available={root.Bounds.Width}");
                }
                foreach (Border row in root.GetVisualDescendants().OfType<Border>().Where(item => item.Classes.Contains("activityRow")))
                {
                    TextBlock detail = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), item => item.Classes.Contains("detailText"));
                    bool hasDetail = ((MessageCenterActivityItem)row.DataContext!).HasDetailLine;
                    Assert.Equal(hasDetail, detail.IsVisible);
                    Assert.Equal(hasDetail, detail.Bounds.Width > 0);
                    // A hidden detail line keeps an empty text layout with a line height, so only a shown one is measured.
                    Assert.True(!hasDetail || detail.TextLayout.Height <= detail.Bounds.Height + 1);
                }
            }
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Activity selections stay visible and leave report history, navigation and selected IC unchanged.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SystemActivitySelectionsPreserveNavigationAndHistory(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("session-activity-inventory");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default)
        { Width = 1440, Height = 900 };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            shell.SelectedTheme = dark ? "Dark" : "Light";
            string navigation = shell.Navigation.NavigationPath;
            string ic = shell.WorkflowSession.SelectedIc;
            ReportHistoryEntryViewModel[] history = [.. shell.Reports.ReportHistoryEntries];
            MessageCenterViewModel center = shell.MessageCenter;
            center.OpenCommand.Execute(null);
            Activate(center.ShowSystemInformationCommand);
            Activate(center.ShowSystemInformationCommand);
            Assert.True(center.IsSystemInformationSelected);
            Assert.False(center.IsDebugActivityExpanded);
            Assert.True(center.IsImportantActivitySelected);
            int importantCount = center.ActivityItems.Count;
            // Startup used to populate the default list; it now belongs to Debug activity.
            Assert.Empty(center.ActivityItems);
            await CaptureAsync(window, "activity-important", dark, chinese);
            Activate(center.ShowWarningActivityCommand);
            Activate(center.ShowWarningActivityCommand);
            Assert.True(center.IsWarningActivitySelected);
            Assert.Empty(center.ActivityItems);
            Assert.True(center.HasNoActivityItems);
            Activate(center.ShowErrorActivityCommand);
            Assert.True(center.IsErrorActivitySelected);
            Assert.Empty(center.ActivityItems);
            Assert.True(center.HasNoActivityItems);
            await CaptureAsync(window, "activity-errors", dark, chinese);
            Activate(center.ShowImportantActivityCommand);
            ToggleDebugSwitch(window);
            Assert.True(center.IsDebugActivityExpanded);
            Assert.True(center.ActivityItems.Count > importantCount);
            await CaptureAsync(window, "activity-debug", dark, chinese);
            Activate(center.ShowRunReportsCommand);
            Assert.False(center.IsSystemInformationSelected);
            Assert.Equal(history, shell.Reports.ReportHistoryEntries);
            center.CloseCommand.Execute(null);
            Assert.False(center.IsOpen);
            Assert.Equal(navigation, shell.Navigation.NavigationPath);
            Assert.Equal(ic, shell.WorkflowSession.SelectedIc);

            void Activate(System.Windows.Input.ICommand command)
            {
                Dispatcher.UIThread.RunJobs();
                Button button = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                    item => item.IsEffectivelyVisible && ReferenceEquals(item.Command, command));
                Assert.True(button.IsEffectivelyEnabled);
                Assert.True(button.Focus(NavigationMethod.Tab));
                window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
                window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
                Dispatcher.UIThread.RunJobs();
                if (button is ToggleButton selector)
                {
                    Assert.True(selector.IsChecked);
                    Assert.Null(selector.FocusAdorner);
                    ContentPresenter presenter = Assert.Single(selector.GetVisualDescendants().OfType<ContentPresenter>(),
                        item => item.Name == "PART_ContentPresenter");
                    // The navigation rail shares the Settings rail focus ring; the activity filter pills keep their own.
                    string focusKey = selector.Classes.Contains("settingsNavItem") ? "NfcAccentBrush" : "NfcAccentBorderStrongBrush";
                    Assert.True(window.TryFindResource(focusKey, window.ActualThemeVariant, out object? focusBrush));
                    Assert.Equal(focusBrush, presenter.BorderBrush);
                    Assert.True(presenter.Bounds.Width > 0 && presenter.Bounds.Height > 0);
                    if (!selector.Classes.Contains("settingsNavItem"))
                    {
                        // An activity filter pill marks its selection with a fill and no border.
                        Assert.True(window.TryFindResource("NfcAccentSurfaceBrush", window.ActualThemeVariant, out object? fillBrush));
                        Assert.Equal(fillBrush, presenter.Background);
                        Color fill = Assert.IsType<ISolidColorBrush>(fillBrush, exactMatch: false).Color;
                        ToggleButton[] resting = [.. window.GetVisualDescendants().OfType<ToggleButton>()
                            .Where(item => item.Classes.Contains("activityFilter") && item.IsChecked != true)];
                        foreach (ToggleButton other in resting)
                        {
                            ContentPresenter surface = Assert.Single(other.GetVisualDescendants().OfType<ContentPresenter>(),
                                item => item.Name == "PART_ContentPresenter");
                            Assert.NotEqual(fill, Assert.IsType<ISolidColorBrush>(surface.Background, exactMatch: false).Color);
                        }

                        // The border seen with keyboard focus is the focus ring, so the frame is checked after focus moves on.
                        Assert.True(resting[0].Focus(NavigationMethod.Tab));
                        Dispatcher.UIThread.RunJobs();
                        Assert.Equal(default, presenter.BorderThickness);
                        Assert.True(selector.Focus(NavigationMethod.Tab));
                        Dispatcher.UIThread.RunJobs();
                    }
                }
            }
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Settings sections keep their real shell host and leave Home workflow state untouched.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task HomeAndSettingsSectionsRemainReachableWithoutWorkflowMutation(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("shell-screen-inventory");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default)
        {
            Width = 1440,
            Height = 900,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            // Diagnostics can still refresh an open Settings page after history is ready.
            await window.StartupWork.WaitAsync(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);
            var shell = (MainWindowViewModel)window.DataContext!;
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            shell.SelectedTheme = dark ? "Dark" : "Light";
            shell.ShowHomeCommand.Execute(null);
            Assert.True(shell.IsHomeVisible);
            Dispatcher.UIThread.RunJobs();
            string subtitle = chinese ? "選擇取代流程。" : "Choose a replacement workflow.";
            Assert.Equal(subtitle, shell.Replace.ReplacePreview.Subtitle);
            TextBlock description = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                item => item.IsEffectivelyVisible && item.Text == subtitle);
            Assert.True(description.Bounds.Width > 0);
            await CaptureAsync(window, "home", dark, chinese);
            string navigation = shell.Navigation.NavigationPath;
            string ic = shell.WorkflowSession.SelectedIc;
            shell.OpenSettingsCommand.Execute(null);
            foreach (SettingsSection section in new[]
            {
                SettingsSection.Preferences, SettingsSection.Overview, SettingsSection.SupportMatrix,
            })
            {
                shell.Settings.SelectSectionCommand.Execute(section);
                Dispatcher.UIThread.RunJobs();
                Assert.True(shell.IsSettingsModalOpen);
                Assert.Equal(section, shell.Settings.SelectedSection);
                Assert.Equal(navigation, shell.Navigation.NavigationPath);
                Assert.Equal(ic, shell.WorkflowSession.SelectedIc);
                Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
                Border surface = Assert.Single(window.GetVisualDescendants().OfType<Border>(),
                    item => item.Name == "SettingsSurface");
                Assert.True(surface.IsEffectivelyVisible);
                Point origin = surface.TranslatePoint(default, window)!.Value;
                Assert.InRange(origin.X, 0, 1440 - surface.Bounds.Width);
                Assert.InRange(origin.Y, 0, 900 - surface.Bounds.Height);
                await CaptureAsync(window, section.ToString(), dark, chinese);
            }
            shell.CloseSettingsCommand.Execute(null);
            Assert.False(shell.IsSettingsModalOpen);
            Assert.True(shell.IsHomeVisible);
            Assert.Equal(navigation, shell.Navigation.NavigationPath);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    // The Debug switch has no command: keyboard activation flips the two-way bound state.
    private static void ToggleDebugSwitch(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        ToggleSwitch toggle = Assert.Single(window.GetVisualDescendants().OfType<ToggleSwitch>(),
            item => item.Name == "DebugActivitySwitch" && item.IsEffectivelyVisible);
        Assert.True(toggle.Focus(NavigationMethod.Tab));
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task CaptureAsync(MainWindow window, string surface, bool dark, bool chinese, int width = 1440, int height = 900)
    {
        using Bitmap frame = await window.CaptureSettledFrameAsync(surface);
        Assert.Equal(1, window.RenderScaling);
        Assert.Equal(dark ? ThemeVariant.Dark : ThemeVariant.Light, window.ActualThemeVariant);
        Assert.Equal(new PixelSize(width, height), frame.PixelSize);
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"{surface}: theme={window.ActualThemeVariant}; language={(chinese ? "zh-TW" : "en")}; scale={window.RenderScaling}; pixels={frame.PixelSize}");
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            _ = Directory.CreateDirectory(directory);
            frame.SavePng(Path.Combine(directory, $"inventory-{surface}-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}.png"));
        }
    }
}
