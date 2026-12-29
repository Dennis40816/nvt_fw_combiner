using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Diagnostics export failures provide safe next steps in both shell languages.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class DiagnosticsExportFailureGuidanceTests
{
    /// <summary>Localized export failure guidance stays fully visible at the minimum window size.</summary>
    [AvaloniaTheory]
    [InlineData(false, "System activity could not be exported.\nDestination: diagnostics.json\nSelect Export and choose another local folder.", false)]
    [InlineData(true, "系統活動無法匯出。\n目的地：diagnostics.json\n請按「匯出」並選擇另一個本機資料夾。", false)]
    [InlineData(false, "System activity could not be exported.\nDestination: diagnostics.json\nSelect Export and choose another local folder.", true)]
    [InlineData(true, "系統活動無法匯出。\n目的地：diagnostics.json\n請按「匯出」並選擇另一個本機資料夾。", true)]
    public async Task ExportFailureStatusProvidesVisibleGuidanceAtMinimumWindowSize(
        bool traditionalChinese,
        string expectedStatus,
        bool revisedWording)
    {
        ShellTextResources text = ShellTextResources.For(
            traditionalChinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.3-test");
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        var exporter = new FailingDiagnosticsExporter();
        var viewModel = new MessageCenterViewModel(
            () => text,
            services.SystemInformation,
            services.ExternalEnvironmentLoader,
            exporter,
            reports,
            static _ => { });
        viewModel.OpenCommand.Execute(null);

        await viewModel.ExportAsync("diagnostics.json", TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, viewModel.ExportStatus);
        Assert.True(viewModel.HasExportFailure);
        SystemActivityEntry failure = Assert.Single(
            services.SystemInformation.Activity,
            static entry => entry.Code == SystemActivityCodes.DiagnosticsExportFailed);
        Assert.Equal(SystemActivityImportance.Important, failure.Importance);
        Assert.Equal(SystemActivityCategory.Diagnostics, failure.Category);
        Assert.Equal(SystemActivitySeverity.Error, failure.Severity);
        Assert.Equal("diagnostics.json", failure.SubjectId);
        Assert.Equal(expectedStatus, text.GetSystemActivityTitle(failure));
        viewModel.ApplyLanguageChanged();
        Assert.Equal(expectedStatus, viewModel.ExportStatus);
        viewModel.ShowWarningActivityCommand.Execute(null);
        if (revisedWording)
        {
            expectedStatus = traditionalChinese
                ? "診斷無法寫入選定的位置。請重試或改選另一個儲存位置。"
                : "Diagnostics could not be written to the selected location. Try again or choose another location.";
            typeof(MessageCenterViewModel).GetProperty(nameof(MessageCenterViewModel.ExportStatus))!
                .SetValue(viewModel, expectedStatus);
            Assert.True(viewModel.HasExportFailure);
        }

        var modal = new MessageCenterModal { DataContext = viewModel };
        var window = new Window
        {
            Width = 980,
            Height = 640,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = modal,
        };
        foreach (string file in new[]
        {
            "MainWindowStyles.axaml",
            "MainWindowButtonStyles.axaml",
            "MainWindowVisualStyles.axaml",
        })
        {
            var source = new Uri($"avares://NvtFwCombiner.Presentation.Avalonia/Styles/{file}");
            window.Styles.Add(new StyleInclude(source) { Source = source });
        }
        try
        {
            window.Show();
            window.Measure(new Size(980, 640));
            window.Arrange(new Rect(0, 0, 980, 640));
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Assert.Equal(new Size(980, 640), window.ClientSize);

            Grid activity = Assert.IsType<Grid>(modal.FindControl<Control>("SystemActivityRoot"));
            Assert.True(activity.IsVisible);
            TextBlock status = Assert.Single(activity.GetVisualDescendants().OfType<TextBlock>(),
                block => block.Text == expectedStatus && block.Classes.Contains("exportFailureStatus"));
            TextBlock notice = Assert.Single(activity.GetVisualDescendants().OfType<TextBlock>(),
                block => block.Text == text.SystemActivityTitle);
            Assert.Equal(text.SystemActivitySubtitle, ToolTip.GetTip(notice));
            ScrollViewer timeline = modal.FindControl<ScrollViewer>("SystemActivityTimelineViewport")!;
            Button refresh = Assert.Single(activity.GetVisualDescendants().OfType<Button>(),
                button => ReferenceEquals(button.Command, viewModel.RefreshCommand));
            Assert.InRange(status.TextLayout.WidthIncludingTrailingWhitespace, 1, status.Bounds.Width + 0.5);
            Assert.InRange(status.TextLayout.Height, 1, status.Bounds.Height + 0.5);
            Assert.All(status.TextLayout.TextLines, line => Assert.False(line.HasCollapsed));

            var statusBounds = new Rect(
                Assert.IsType<Point>(status.TranslatePoint(default, activity)), status.Bounds.Size);
            foreach (Control neighbor in new Control[] { timeline, refresh })
            {
                var neighborBounds = new Rect(
                    Assert.IsType<Point>(neighbor.TranslatePoint(default, activity)), neighbor.Bounds.Size);
                Assert.False(statusBounds.Intersects(neighborBounds),
                    $"{expectedStatus}: status {statusBounds} intersects {neighbor.GetType().Name} {neighborBounds}.");
            }
            foreach (Control container in status.GetVisualAncestors().OfType<Control>())
            {
                var bounds = new Rect(
                    Assert.IsType<Point>(status.TranslatePoint(default, container)), status.Bounds.Size);
                Assert.True(bounds.Left >= -0.5 && bounds.Top >= -0.5 &&
                    bounds.Right <= container.Bounds.Width + 0.5 && bounds.Bottom <= container.Bounds.Height + 0.5,
                    $"{expectedStatus}: status {bounds} is outside {container.GetType().Name} {container.Bounds.Size}.");
            }

            // Keep the existing short success message on one line in the same footer.
            exporter.ShouldFail = false;
            await viewModel.ExportAsync("diagnostics.json", TestContext.Current.CancellationToken);
            Assert.False(viewModel.HasExportFailure);
            Assert.Equal(text.DiagnosticsExportedLabel, status.Text);
            Assert.DoesNotContain("exportFailureStatus", status.Classes);
            window.Measure(new Size(980, 640));
            window.Arrange(new Rect(0, 0, 980, 640));
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            _ = Assert.Single(status.TextLayout.TextLines);
            viewModel.ReportExportFailure();
            viewModel.ApplyLanguageChanged();
            // Previously a language refresh dismissed the failure even when the filter hid its activity row.
            Assert.True(viewModel.HasExportFailure);
            Assert.Equal(text.DiagnosticsExportFailedLabel, viewModel.ExportStatus);
            viewModel.ReportExportFailure();
            await viewModel.RefreshCommand.ExecuteAsync(null);
            Assert.False(viewModel.HasExportFailure);
            Assert.Equal(string.Empty, viewModel.ExportStatus);
            viewModel.ReportExportFailure();
            viewModel.CloseCommand.Execute(null);
            viewModel.OpenCommand.Execute(null);
            Assert.False(viewModel.HasExportFailure);
            Assert.Equal(string.Empty, viewModel.ExportStatus);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>One failure remains visible once across filters and language changes, with captures before assertions.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ExportFailureAppearsOnceInBothLanguagesAndThemes(bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("export-failure-message");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 980, 640, dark, chinese);
        MessageCenterViewModel center = host.Shell.MessageCenter;
        center.OpenCommand.Execute(null);
        host.Render();
        MessageCenterModal modal = host.Window.GetVisualDescendants().OfType<MessageCenterModal>().Single();
        await modal.ExportWithPickerAsync(_ => Task.FromException<string?>(new IOException("export picker unavailable")));
        host.Render();
        host.Capture($"message-center-export-failed-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");

        string expected = chinese ? "系統活動無法匯出。\n請按「匯出」並選擇另一個本機資料夾。"
            : "System activity could not be exported.\nSelect Export and choose another local folder.";
        // Before deduplication both the activity row and footer showed this message.
        AssertShownOnce(modal, expected);
        // Preservation: the existing activity row retains the failure, and the action matches its wording.
        _ = Assert.Single(center.ActivityItems, item => item.Title == expected && item.IsError);
        // Export is an icon button, so its tooltip carries the word the failure message asks the user to select.
        _ = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible &&
            Equals(ToolTip.GetTip(button), chinese ? "匯出" : "Export"));
        center.ShowWarningActivityCommand.Execute(null);
        host.Render();
        // Preservation: a filter hiding the error must still leave one immediate footer message.
        _ = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == expected);
        for (int change = 0; change < 2; change++)
        {
            bool translatedChinese = change == 0 ? !chinese : chinese;
            host.Shell.SelectedLanguage = translatedChinese ? "Traditional Chinese" : "English";
            host.Render();
            string translated = translatedChinese ? "系統活動無法匯出。\n請按「匯出」並選擇另一個本機資料夾。"
                : "System activity could not be exported.\nSelect Export and choose another local folder.";
            // Previously changing language cleared the footer, leaving no failure in the Warnings filter.
            _ = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == translated);
        }
        center.ShowErrorActivityCommand.Execute(null);
        host.Render();
        // Before deduplication this also finds two messages in the Errors filter.
        AssertShownOnce(modal, expected);
    }

    // The activity row splits a message into a headline and guidance. The footer would repeat both in one block.
    private static void AssertShownOnce(MessageCenterModal modal, string message)
    {
        string[] lines = message.Split('\n', 2);
        string[] visible = [.. modal.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible)
            .Select(block => block.Text ?? string.Empty)];
        _ = Assert.Single(visible, text => text == lines[0]);
        _ = Assert.Single(visible, text => text.Split('\n')[0] == lines[1]);
        string all = string.Join('\n', visible);
        foreach (string line in lines)
        {
            Assert.Equal(2, all.Split(line).Length);
        }
    }

    private sealed class FailingDiagnosticsExporter : ISystemDiagnosticsExporter
    {
        public bool ShouldFail { get; set; } = true;

        public ValueTask ExportAsync(
            SystemDiagnosticsBundle bundle,
            string destinationPath,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ShouldFail ? ValueTask.FromException(new IOException("private exporter detail")) : ValueTask.CompletedTask;
        }
    }
}
