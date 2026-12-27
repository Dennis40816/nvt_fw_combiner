using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>The System Activity surface stays inside the minimum window in both themes and languages.</summary>
    [AvaloniaFact]
    public async Task MessageCenterActivityFitsCompactLocalizedWindow()
    {
        foreach ((bool useDarkTheme, ShellLanguage language) in new[]
        {
            (false, ShellLanguage.English),
            (true, ShellLanguage.English),
            (false, ShellLanguage.ChineseTraditional),
            (true, ShellLanguage.ChineseTraditional),
        })
        {
            MainWindowViewModel viewModel = await Task.Run(
                () => PresentationTestHost.CreateViewModel(language),
                TestContext.Current.CancellationToken);
            viewModel.MessageCenter.OpenCommand.Execute(null);
            viewModel.MessageCenter.ToggleDebugActivityCommand.Execute(null);
            // Exercise the constrained viewport even when startup recorded only one event.
            for (int i = 0; i < 8; i++)
            {
                viewModel.RecordStartupDuration(TimeSpan.FromMilliseconds(i + 1));
            }
            var modal = new MessageCenterModal { DataContext = viewModel.MessageCenter };
            var window = new Window
            {
                Width = 980,
                Height = 640,
                DataContext = viewModel,
                RequestedThemeVariant = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = modal,
            };
            AddMessageCenterStyles(window);
            try
            {
                window.Show();
                window.Measure(new Size(980, 640));
                window.Arrange(new Rect(0, 0, 980, 640));
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();

                Border surface = Assert.IsType<Border>(modal.FindControl<Control>("MessageCenterSurface"));
                Grid activity = Assert.IsType<Grid>(modal.FindControl<Control>("SystemActivityRoot"));
                ScrollViewer timeline = Assert.IsType<ScrollViewer>(
                    modal.FindControl<Control>("SystemActivityTimelineViewport"));
                Point surfaceOrigin = Assert.IsType<Point>(surface.TranslatePoint(new Point(), modal));
                Assert.True(surfaceOrigin.X >= 0 && surfaceOrigin.Y >= 0);
                Assert.True(surfaceOrigin.X + surface.Bounds.Width <= 980);
                Assert.True(surfaceOrigin.Y + surface.Bounds.Height <= 640);
                Assert.True(activity.Bounds.Width > 560);
                Assert.True(timeline.Bounds.Height > 220);
                Assert.True(timeline.Extent.Height > timeline.Viewport.Height);
                // The previous startup title lacks its sentence punctuation (and English article).
                string startupTitle = language == ShellLanguage.ChineseTraditional
                    ? "應用程式已啟動。" : "The application started.";
                Assert.Contains(activity.GetVisualDescendants().OfType<TextBlock>(),
                    block => block.IsEffectivelyVisible && block.Text == startupTitle);
                Border success = timeline.GetVisualDescendants().OfType<Border>().First(row =>
                    row.Classes.Contains("activityRow") && row.DataContext is MessageCenterActivityItem { IsSuccess: true });
                TextBlock status = Assert.Single(success.GetVisualDescendants().OfType<TextBlock>(),
                    block => block.Classes.Contains("activityStatus"));
                bool chinese = language == ShellLanguage.ChineseTraditional;
                Assert.Equal(chinese ? "成功" : "Success", status.Text);
                Assert.Contains(chinese ? ". 成功. " : ". Success. ", AutomationProperties.GetName(success), StringComparison.Ordinal);
                Assert.All(
                    activity.GetVisualDescendants().OfType<Button>().Where(static button => button.IsVisible),
                    button => AssertControlFits(button, activity));
                using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
                Assert.NotNull(frame);
                string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
                if (!string.IsNullOrWhiteSpace(outputDirectory))
                {
                    _ = Directory.CreateDirectory(outputDirectory);
                    string themeName = useDarkTheme ? "dark" : "light";
                    string languageName = language == ShellLanguage.English ? "en" : "zh-tw";
                    await using FileStream output = File.Create(Path.Combine(
                        outputDirectory,
                        $"system-activity-compact-980x640-{themeName}-{languageName}.png"));
                    frame.SavePng(output);
                }
            }
            finally
            {
                window.Close();
            }
        }
    }

    /// <summary>The approved 1440x900 activity layout has identical Light and Dark geometry.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MessageCenterActivityReferenceGeometryMatchesInBothThemes(bool useDarkTheme)
    {
        PresentationHostServices services = await Task.Run(() => PresentationTestHost.CreateServices("test"),
            TestContext.Current.CancellationToken);
        MainWindowViewModel viewModel = ShellViewModelFactory.Create(services);
        // Seed the reference mix for layout only. The producer tests cover actual Debug disclosure.
        foreach ((string code, SystemActivitySeverity severity) in new[]
        {
            (SystemActivityCodes.BuildCompleted, SystemActivitySeverity.Success),
            (SystemActivityCodes.BuildFailed, SystemActivitySeverity.Error),
            (SystemActivityCodes.PreviewFailed, SystemActivitySeverity.Warning),
        })
        {
            services.SystemInformation.RecordActivity(new SystemActivityDraft(
                code, SystemActivityImportance.Important, SystemActivityCategory.Composition, severity));
        }
        viewModel.MessageCenter.OpenCommand.Execute(null);
        var modal = new MessageCenterModal
        {
            DataContext = viewModel.MessageCenter,
        };
        var window = new Window
        {
            Width = 1440,
            Height = 900,
            DataContext = viewModel,
            RequestedThemeVariant = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = modal,
        };
        AddMessageCenterStyles(window);
        try
        {
            window.Show();
            window.Measure(new Size(1440, 900));
            window.Arrange(new Rect(0, 0, 1440, 900));
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            Border surface = Assert.IsType<Border>(modal.FindControl<Control>("MessageCenterSurface"));
            Grid body = Assert.IsType<Grid>(modal.FindControl<Control>("MessageCenterBody"));
            Border navigation = Assert.IsType<Border>(modal.FindControl<Control>("MessageCenterNavigationRail"));
            Grid activity = Assert.IsType<Grid>(modal.FindControl<Control>("SystemActivityRoot"));
            ScrollViewer timeline = Assert.IsType<ScrollViewer>(modal.FindControl<Control>("SystemActivityTimelineViewport"));
            Button close = Assert.IsType<Button>(modal.FindControl<Control>("CloseButton"));
            // The design draws the cross thinner than the shared close button.
            Assert.Equal(1.35, Assert.Single(close.GetVisualDescendants().OfType<ShapePath>()).StrokeThickness);

            // Shared shell follows the owner-approved Run reports reference; compact layout retains its fit gate.
            Assert.InRange(surface.Bounds.Width, 1391.5, 1392.5);
            Assert.InRange(surface.Bounds.Height, 867.5, 868.5);
            Assert.InRange(body.Bounds.Height, 799.5, 800.5);
            Assert.InRange(navigation.Bounds.Width, 295.5, 296.5);
            RadioButton[] items = [.. navigation.GetVisualDescendants().OfType<RadioButton>()];
            Assert.Equal(2, items.Length);
            for (int index = 0; index < items.Length; index++)
            {
                RadioButton item = items[index];
                TextBlock label = Assert.Single(item.GetVisualDescendants().OfType<TextBlock>());
                ShapePath icon = Assert.Single(item.GetVisualDescendants().OfType<ShapePath>());
                Assert.Equal(13, label.FontSize);
                Assert.Equal(83, label.TranslatePoint(default, window)!.Value.X, 0.5);
                Assert.Equal(new Size(20, 20), icon.Bounds.Size);
                Assert.Equal(51, icon.TranslatePoint(default, window)!.Value.X, 0.5);
                Assert.Equal(101 + (44 * index), item.TranslatePoint(default, window)!.Value.Y, 0.5);
                AssertBrushMatchesThemeToken(label.Foreground, index == 0 ? "NfcTextBrush" : "NfcAccentStrongBrush", useDarkTheme);
            }
            Assert.Equal(32, close.Bounds.Width);
            Assert.Equal(close.Bounds.Width, close.Bounds.Height);
            Assert.Equal(new Size(10, 10), Assert.IsType<ShapePath>(close.Content).Bounds.Size);
            Assert.InRange(activity.Bounds.Width, 1029.5, 1030.5);
            Button export = modal.FindControl<Button>("ExportActivityButton")!;
            Button refresh = Assert.Single(activity.GetVisualDescendants().OfType<Button>(),
                button => button.Command == viewModel.MessageCenter.RefreshCommand);
            Assert.InRange(export.TranslatePoint(default, window)!.Value.X, 1306, 1308);
            Assert.InRange(refresh.TranslatePoint(default, window)!.Value.X, 1350, 1352);
            Assert.Equal(new Size(18, 18), Assert.IsType<ShapePath>(export.Content).Bounds.Size);
            Assert.Equal(new Size(18, 18), Assert.IsType<ShapePath>(refresh.Content).Bounds.Size);
            foreach (Control tool in new Control[] { export, refresh, modal.FindControl<ToggleSwitch>("DebugActivitySwitch")! })
            {
                Assert.InRange(tool.TranslatePoint(new Point(0, tool.Bounds.Height / 2), window)!.Value.Y, 120, 122);
            }
            RadioButton[] filters = [.. activity.GetVisualDescendants().OfType<RadioButton>()];
            Assert.Equal(3, filters.Length);
            Assert.True(filters[0].IsChecked);
            foreach (RadioButton filter in filters)
            {
                Assert.Equal(32, filter.Bounds.Height);
                Assert.InRange(filter.TranslatePoint(default, window)!.Value.Y, 152, 154);
                ContentPresenter presenter = Assert.Single(filter.GetVisualDescendants().OfType<ContentPresenter>(),
                    control => control.Name == "PART_ContentPresenter");
                Assert.Equal(default, presenter.BorderThickness);
                if (filter.IsChecked == true)
                {
                    AssertBrushMatchesThemeToken(presenter.Background, "NfcAccentSurfaceBrush", useDarkTheme);
                }
            }
            Border list = Assert.IsType<Border>(timeline.Parent);
            Assert.Equal(new Thickness(1), list.BorderThickness);
            Assert.InRange(list.TranslatePoint(default, window)!.Value.Y, 200, 202);
            Border[] rows = [.. timeline.GetVisualDescendants().OfType<Border>().Where(control => control.Classes.Contains("activityRow"))];
            Assert.True(rows.Length >= 3);
            Assert.InRange(rows[^1].Bounds.Height, 47, 49);
            Assert.InRange(rows[^2].Bounds.Height, 60, 62);
            // The frame closes the list: the last row's 1 px separator stays outside it.
            Assert.Equal(rows.Sum(row => row.Bounds.Height) - 1, timeline.Extent.Height, 0.5);
            Assert.InRange(timeline.Bounds.Height, timeline.Extent.Height - 1, timeline.Extent.Height + 1);
            foreach ((string role, double x) in new[] { ("activityTime", 370d), ("activityStatus", 482d), ("activityTitle", 586d) })
            {
                TextBlock cell = Assert.Single(rows[0].GetVisualDescendants().OfType<TextBlock>(), block => block.Classes.Contains(role));
                Assert.Equal(13, cell.FontSize);
                Assert.InRange(Math.Abs(cell.TranslatePoint(default, window)!.Value.X - x), 0, 1);
            }

            using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
            Assert.NotNull(frame);
            string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
            if (!string.IsNullOrWhiteSpace(outputDirectory))
            {
                _ = Directory.CreateDirectory(outputDirectory);
                string themeName = useDarkTheme ? "dark" : "light";
                string outputPath = Path.Combine(
                    outputDirectory,
                    $"system-activity-reference-1440x900-{themeName}.png");
                await using FileStream output = File.Create(outputPath);
                frame.SavePng(output);
            }
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The Debug text toggles like the switch, and the accessible name does not change with the state.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MessageCenterDebugTextTogglesTheSwitchUnderOneName(bool useDarkTheme)
    {
        MainWindowViewModel viewModel = await Task.Run(
            () => PresentationTestHost.CreateViewModel(),
            TestContext.Current.CancellationToken);
        viewModel.MessageCenter.OpenCommand.Execute(null);
        viewModel.MessageCenter.ShowSystemInformationCommand.Execute(null);
        var modal = new MessageCenterModal { DataContext = viewModel.MessageCenter };
        var window = new Window
        {
            Width = 1440,
            Height = 900,
            RequestedThemeVariant = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = modal,
        };
        AddMessageCenterStyles(window);
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            ToggleSwitch toggle = Assert.IsType<ToggleSwitch>(modal.FindControl<Control>("DebugActivitySwitch"));
            TextBlock text = Assert.IsType<TextBlock>(modal.FindControl<Control>("DebugActivitySwitchText"));
            string offName = Assert.IsType<string>(AutomationProperties.GetName(toggle));
            Assert.Equal(text.Text, offName);
            Assert.False(toggle.IsChecked);

            Click(text);
            Assert.True(viewModel.MessageCenter.IsDebugActivityExpanded);
            Assert.True(toggle.IsChecked);
            Assert.Equal(offName, AutomationProperties.GetName(toggle));
            Border onTrack = Assert.Single(toggle.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "SwitchKnobBounds");
            Assert.True(window.TryFindResource("NfcAccentBrush", window.ActualThemeVariant, out object? accent));
            Assert.Equal(
                Assert.IsType<ISolidColorBrush>(accent, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(onTrack.Background, exactMatch: false).Color);

            Click(text);
            Assert.False(viewModel.MessageCenter.IsDebugActivityExpanded);
            Assert.False(toggle.IsChecked);
        }
        finally
        {
            window.Close();
        }

        void Click(Control target)
        {
            Point center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            // Move away so the switch color is read in its resting state.
            window.MouseMove(new Point(1, 1));
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void AddMessageCenterStyles(Window window)
    {
        foreach (Uri source in new[]
        {
            ProductionMainWindowStylesUri,
            ProductionButtonStylesUri,
            ProductionVisualStylesUri,
        })
        {
            window.Styles.Add(new StyleInclude(source) { Source = source });
        }
    }

    private static void AssertControlFits(Control control, Visual ancestor)
    {
        Point origin = Assert.IsType<Point>(control.TranslatePoint(new Point(), ancestor));
        Assert.True(origin.X >= -0.5, $"{control.GetType().Name} starts at x={origin.X:F1}.");
        Assert.True(
            origin.X + control.Bounds.Width <= ancestor.Bounds.Width + 0.5,
            $"{control.GetType().Name} ends at x={origin.X + control.Bounds.Width:F1} " +
            $"outside {ancestor.Bounds.Width:F1}.");
    }
}
