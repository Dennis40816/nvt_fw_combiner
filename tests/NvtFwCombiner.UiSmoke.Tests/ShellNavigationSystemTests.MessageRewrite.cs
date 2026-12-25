using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>The actual startup producer records readiness at the existing Debug level.</summary>
    [Fact]
    public void StartupReadinessIsHiddenUntilDebugActivityIsExpanded()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();

        shell.RecordStartupDuration(TimeSpan.FromMilliseconds(1250));

        Assert.DoesNotContain(shell.MessageCenter.ActivityItems, row => row.Title == "Application ready");
        shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
        MessageCenterActivityItem row = Assert.Single(shell.MessageCenter.ActivityItems,
            item => item.Title == "Application ready");
        Assert.Equal("Startup time: 1,250 ms", row.Detail);
        Assert.Equal(SystemActivitySeverity.Success, row.Severity);
    }

    /// <summary>Actual run completion producers keep success in Debug and failures in the default list.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task RunCompletionDisclosurePreservesOutcomesAndRetranslatesHistory(bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("message-center-completion");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1440, 900, dark, chinese);
        MainWindowViewModel shell = host.Shell;
        foreach ((bool build, bool succeeded) in new[] { (false, true), (true, true), (false, false), (true, false) })
        {
            CompositionRunContext context = shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: build);
            ValueTask<CompositionRunOutcome> Run(CompositionRunProgressFeed progress, CancellationToken cancellationToken)
            {
                return ValueTask.FromResult<CompositionRunOutcome>(BuildOutcomeTests.CreateRunResult(succeeded, outputPath: null));
            }
            await shell.RunCompositionAsync(context, build, Run, static (_, _) => { });
            // This already passes: changing disclosure must not reclassify the actual operation outcome.
            Assert.Equal(succeeded, context.Owner.LastRunResult.Succeeded);
        }
        shell.Reports.CloseReportCommand.Execute(null);
        MessageCenterViewModel center = shell.MessageCenter;
        center.ShowSystemInformationCommand.Execute(null);
        center.OpenCommand.Execute(null);
        string[] completedTitles = chinese
            ? ["應用程式已啟動。", "Preview 已完成。", "Build 已完成。"]
            : ["The application started.", "Preview completed.", "Build completed."];
        foreach (string title in completedTitles)
        {
            // Together with the exact Debug titles below, this rejects the old Important classification.
            Assert.DoesNotContain(center.ActivityItems, row => row.Title == title);
        }
        string[] failureTitles = chinese
            ? ["Preview 需要確認。\n請開啟「執行報告」查看詳細內容。", "Build 失敗。\n請開啟「執行報告」查看詳細內容。"]
            : ["Preview needs attention.\nOpen Run reports for details.", "Build failed.\nOpen Run reports for details."];
        foreach (string title in failureTitles)
        {
            // These visibility and Error-severity guards already pass before the change.
            Assert.Equal(SystemActivitySeverity.Error, Assert.Single(center.ActivityItems, row => row.Title == title).Severity);
        }
        host.Render();
        foreach (string title in failureTitles)
        {
            AssertActivityLines(host.Window, title);
        }
        string capture = $"message-center-completion-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}";
        host.Capture(capture + "-default");
        center.ToggleDebugActivityCommand.Execute(null);
        foreach (string title in completedTitles)
        {
            // Old success/startup titles lack the approved sentence text.
            MessageCenterActivityItem row = Assert.Single(center.ActivityItems, row => row.Title == title);
            Assert.Equal(title == completedTitles[0] ? SystemActivitySeverity.Information : SystemActivitySeverity.Success, row.Severity);
        }
        host.Render();
        host.Capture(capture + "-debug");
        shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        host.Render();
        string[] translatedTitles = chinese
            ? ["The application started.", "Preview completed.", "Build completed."]
            : ["應用程式已啟動。", "Preview 已完成。", "Build 已完成。"];
        foreach (string title in translatedTitles)
        {
            // The same saved entries must acquire the other language's approved sentences.
            _ = Assert.Single(center.ActivityItems, row => row.Title == title);
        }
    }

    private static void AssertActivityLines(Window window, string message)
    {
        Border row = Assert.Single(window.GetVisualDescendants().OfType<Border>(), border =>
            border.IsEffectivelyVisible && border.Classes.Contains("activityRow") &&
            border.DataContext is MessageCenterActivityItem item && item.Title == message);
        TextBlock title = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Classes.Contains("activityTitle"));
        TextBlock detail = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Classes.Contains("activityDetail"));
        string[] expected = message.Split('\n', 2);
        Assert.Equal(expected[0], title.Text);
        // Debug activity adds the source on its own line under the guidance.
        string source = ((MessageCenterActivityItem)row.DataContext!).Category;
        Assert.Equal(source.Length == 0 ? expected[1] : $"{expected[1]}\n{source}", detail.Text);
        Assert.Equal(FontWeight.Bold, title.FontWeight);
        Assert.Equal(FontWeight.Normal, detail.FontWeight);
        Assert.True(window.TryFindResource("NfcTextMutedBrush", window.ActualThemeVariant, out object? muted));
        Assert.Equal(muted, detail.Foreground);
    }

    /// <summary>Active warning text is visible in System activity and follows the current snapshot.</summary>
    [AvaloniaTheory]
    [InlineData(false, ExternalProcessorEnvironmentState.LastKnownGood, false, false)]
    [InlineData(true, ExternalProcessorEnvironmentState.LastKnownGood, false, false)]
    [InlineData(false, ExternalProcessorEnvironmentState.Unavailable, false, false)]
    [InlineData(true, ExternalProcessorEnvironmentState.Unavailable, false, false)]
    [InlineData(false, ExternalProcessorEnvironmentState.LastKnownGood, true, false)]
    [InlineData(true, ExternalProcessorEnvironmentState.LastKnownGood, true, false)]
    [InlineData(false, ExternalProcessorEnvironmentState.Unavailable, true, false)]
    [InlineData(true, ExternalProcessorEnvironmentState.Unavailable, true, false)]
    [InlineData(false, ExternalProcessorEnvironmentState.Unavailable, false, true)]
    [InlineData(true, ExternalProcessorEnvironmentState.Unavailable, false, true)]
    [InlineData(false, ExternalProcessorEnvironmentState.Unavailable, true, true)]
    [InlineData(true, ExternalProcessorEnvironmentState.Unavailable, true, true)]
    public async Task ActiveWarningsAppearInDefaultActivityUntilResolved(
        bool chinese, ExternalProcessorEnvironmentState environmentState, bool dark, bool blockedCatalog)
    {
        SequencedCatalog catalog = new(
            Result(blockedCatalog ? CanonicalSupportMatrixCatalogState.ColdStartBlocked
                : CanonicalSupportMatrixCatalogState.LastKnownGood, blockedCatalog ? null : Matrix("retained")),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix("current")));
        var environment = new MessageRewriteEnvironment(environmentState);
        var diagnostics = new SystemInformationService("test", catalog, catalog, environment,
            new StubRuntimeProbe(), new StubClock());
        ShellTextResources text = ShellTextResources.For(chinese
            ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var center = new MessageCenterViewModel(() => text, diagnostics, environment,
            new CapturingDiagnosticsExporter(), new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        string catalogMessage = blockedCatalog
            ? chinese
                ? "功能目錄無法使用。\n目前沒有有效的目錄快照；Build 需要有效快照。\n請在「系統活動」按「重新整理」。"
                : "The capability catalog is unavailable.\nNo valid catalog snapshot is active; Build requires one.\nSelect Refresh in System activity."
            : chinese
                ? "功能目錄無法重新整理。\n目前仍使用先前有效的目錄。\n請在「系統活動」按「重新整理」。"
                : "The capability catalog could not be refreshed.\nThe previous valid catalog remains active.\nSelect Refresh in System activity.";
        string toolMessage = environmentState == ExternalProcessorEnvironmentState.LastKnownGood
            ? chinese
                ? "外部工具無法重新整理。\n目前仍使用先前的工具環境。\n請在「系統活動」按「重新整理」。"
                : "External tools could not be refreshed.\nThe previous tool environment remains active.\nSelect Refresh in System activity."
            : chinese
                ? "外部工具無法使用。\n請檢查外部工具設定檔。\n然後在「系統活動」按「重新整理」。"
                : "External tools are unavailable.\nCheck the external tool configuration files.\nThen select Refresh in System activity.";
        string[] expected = [catalogMessage, toolMessage];
        // Only the blocking catalog diagnostic is an error; every other current diagnostic is a warning.
        string[] errorMessages = blockedCatalog ? [catalogMessage] : [];
        string[] warningMessages = [.. expected.Except(errorMessages, StringComparer.Ordinal)];
        SystemInformationSnapshot snapshot = diagnostics.Current;
        SystemActivityEntry[] activations = [.. diagnostics.Activity.Where(
            entry => entry.Code == SystemActivityCodes.DiagnosticActivated)];

        center.OpenCommand.Execute(null);
        using TempWorkspace workspace = TempWorkspace.Create("message-center-copy");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1440, 900, dark, chinese);
        host.Shell.MessageCenter.OpenCommand.Execute(null);
        host.Render();
        MessageCenterModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<MessageCenterModal>());
        modal.DataContext = center;
        host.Render();
        string capture = $"message-center-{(blockedCatalog ? "blocked" : "retained")}-{environmentState}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}";

        Assert.True(center.IsSystemInformationSelected);
        Assert.False(center.IsDebugActivityExpanded);
        // Previously startup and activation history added duplicate rows beside the current warnings.
        Assert.Equal(expected.Length, center.ActivityItems.Count);
        Assert.All(activations, entry => Assert.DoesNotContain(center.ActivityItems,
            row => row.Title == text.GetSystemActivityTitle(entry)));
        // These badge, severity and Build decisions already pass and must not follow display filtering.
        Assert.Equal(expected.Length, center.ActiveBadgeCount);
        Assert.Equal(blockedCatalog, snapshot.IsBuildBlocked);
        Assert.Equal(blockedCatalog, center.IsGlobalBuildBlocked);
        Assert.Equal(blockedCatalog ? SystemDiagnosticSeverity.Blocking : SystemDiagnosticSeverity.Warning,
            snapshot.ActiveDiagnostics.Single(diagnostic => diagnostic.Code == (blockedCatalog
                ? SystemDiagnosticCodes.CapabilityCatalogUnavailable : SystemDiagnosticCodes.CapabilityCatalogLastKnownGood)).Severity);
        Assert.Equal(activations, diagnostics.CreateBundle().Activities.Where(
            entry => entry.Code == SystemActivityCodes.DiagnosticActivated));
        foreach (string message in expected)
        {
            // The previous long copy cannot satisfy the exact row or rendered-title checks.
            MessageCenterActivityItem row = Assert.Single(center.ActivityItems, item => item.Title == message);
            AssertActivityLines(host.Window, message);
            bool isError = errorMessages.Contains(message, StringComparer.Ordinal);
            Assert.Equal(isError ? SystemActivitySeverity.Error : SystemActivitySeverity.Warning, row.Severity);
            Assert.Equal(isError ? (chinese ? "錯誤" : "Error") : (chinese ? "警告" : "Warning"), row.Status);
            Assert.Contains(message, row.AccessibleText, StringComparison.Ordinal);
        }
        // The new copy names these actions; an icon button and the switch carry the name as tooltip.
        Assert.Equal(chinese ? "重新整理" : "Refresh", ToolTip.GetTip(
            Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button.Command == center.RefreshCommand)));
        Assert.Equal(chinese ? "顯示 Debug 活動" : "Show Debug activity", ToolTip.GetTip(
            Assert.Single(modal.GetVisualDescendants().OfType<ToggleSwitch>(), toggle => toggle.Name == "DebugActivitySwitch")));
        host.Capture(capture + "-warnings");
        center.ToggleDebugActivityCommand.Execute(null);
        foreach (SystemActivityEntry activation in activations)
        {
            MessageCenterActivityItem history = Assert.Single(center.ActivityItems,
                row => row.Title == text.GetSystemActivityTitle(activation));
            // Producer diagnostics remain available on hover without entering the visible message.
            ActionableSystemDiagnostic diagnostic = Assert.IsType<ActionableSystemDiagnostic>(activation.Diagnostic);
            Assert.Empty(history.Detail);
            Assert.Contains(diagnostic.Message, history.ToolTip, StringComparison.Ordinal);
            Assert.Contains(diagnostic.Action, history.ToolTip, StringComparison.Ordinal);
            Assert.Contains(diagnostic.Code, history.AccessibleText, StringComparison.Ordinal);
            Assert.Contains(diagnostic.Message, history.AccessibleText, StringComparison.Ordinal);
            Assert.Contains(diagnostic.Action, history.AccessibleText, StringComparison.Ordinal);
        }
        host.Render();
        host.Capture(capture + "-active-debug");
        center.ToggleDebugActivityCommand.Execute(null);
        center.ShowWarningActivityCommand.Execute(null);
        Assert.All(center.ActivityItems, row => Assert.True(row.IsWarning));
        Assert.Equal(warningMessages, center.ActivityItems.Select(row => row.Title));
        center.ShowErrorActivityCommand.Execute(null);
        Assert.Equal(errorMessages, center.ActivityItems.Select(row => row.Title));
        host.Render();
        // The old text only names the filter, which cannot reveal events that are visible in Debug only.
        string emptyActivity = chinese ? "沒有符合此篩選條件的事件。請切換篩選條件，或顯示 Debug 活動。"
            : "No events match this filter. Change the filter or show Debug activity.";
        Assert.Equal(!blockedCatalog, modal.GetVisualDescendants().OfType<TextBlock>().Any(
            block => block.IsEffectivelyVisible && block.Text == emptyActivity));
        host.Capture(capture + (blockedCatalog ? "-errors" : "-activity-empty"));
        Assert.Same(snapshot, diagnostics.Current);

        environment.Current = environment.Current with { State = ExternalProcessorEnvironmentState.Current };
        _ = diagnostics.Refresh(reloadCatalog: true, TestContext.Current.CancellationToken);
        center.ShowImportantActivityCommand.Execute(null);
        Assert.DoesNotContain(center.ActivityItems, row => expected.Contains(row.Title, StringComparer.Ordinal));
        Assert.Equal(0, center.ActiveBadgeCount);
        // Old startup classification leaves an extra row; old activation/resolution titles are generic.
        Assert.Equal(activations.Length * 2, center.ActivityItems.Count);
        foreach (SystemActivityEntry activation in activations)
        {
            _ = Assert.Single(center.ActivityItems, row => row.Title == text.GetSystemActivityTitle(activation));
            SystemActivityEntry resolved = Assert.Single(diagnostics.Activity,
                entry => entry.Code == SystemActivityCodes.DiagnosticResolved && entry.SubjectId == activation.SubjectId);
            Assert.Equal(activation.Diagnostic, resolved.Diagnostic);
            _ = Assert.Single(center.ActivityItems, row => row.Title == text.GetSystemActivityTitle(resolved));
        }
        // Recovery must keep its existing Build decision and retain the original history in exports.
        Assert.False(center.IsGlobalBuildBlocked);
        Assert.Equal(activations, diagnostics.CreateBundle().Activities.Where(
            entry => entry.Code == SystemActivityCodes.DiagnosticActivated));
        host.Render();
        host.Capture(capture + "-resolved");
        center.ToggleDebugActivityCommand.Execute(null);
        host.Render();
        host.Capture(capture + "-resolved-debug");
        foreach (ShellLanguage language in new[]
                 { chinese ? ShellLanguage.English : ShellLanguage.ChineseTraditional,
                   chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English })
        {
            text = ShellTextResources.For(language);
            center.ApplyLanguageChanged();
            host.Render();
            foreach (SystemActivityEntry entry in diagnostics.Activity.Where(entry => entry.Diagnostic is not null))
            {
                // Retranslation preserves the producer detail in the hover disclosure.
                MessageCenterActivityItem history = Assert.Single(center.ActivityItems,
                    row => row.Title == text.GetSystemActivityTitle(entry));
                Assert.Empty(history.Detail);
                Assert.Contains(entry.Diagnostic!.Message, history.ToolTip, StringComparison.Ordinal);
                Assert.Contains(modal.GetVisualDescendants().OfType<Border>(),
                    border => AutomationProperties.GetName(border) == history.AccessibleText);
                AssertActivityLines(host.Window, history.Title);
            }
        }
        center.ToggleDebugActivityCommand.Execute(null);
        center.OpenRunReportsCommand.Execute(null);
        host.Render();
        // The old report empty state has no loading guidance. The report history panel shares this text and has
        // no Load report button, so the text must not tell the user to press one.
        string emptyReports = chinese ? "尚無報告。載入已儲存的報告後會顯示在這裡。"
            : "No reports yet. Load a saved report to see it here.";
        Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == emptyReports);
        // The Message Center keeps its Load report button beside that text in both languages.
        Button load = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button.Name == "LoadRunReportButton");
        Assert.Contains(load.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.IsEffectivelyVisible && block.Text == (chinese ? "載入報告" : "Load report"));
        host.Capture(capture + "-reports-empty");
    }

    /// <summary>The badge counts active diagnostics, regardless of activity filters and disclosure.</summary>
    [Fact]
    public void ActivityDisclosureDoesNotChangeBadgeCountOrAccessibleName()
    {
        var catalog = new StubCatalog();
        var environment = new MessageRewriteEnvironment(ExternalProcessorEnvironmentState.Unavailable);
        var diagnostics = new SystemInformationService("test", catalog, catalog, environment,
            new StubRuntimeProbe(), new StubClock());
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        var center = new MessageCenterViewModel(() => text, diagnostics, environment,
            new CapturingDiagnosticsExporter(), new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        SystemInformationSnapshot snapshot = diagnostics.Current;

        Assert.Equal(2, snapshot.ActiveDiagnostics.Count);
        Assert.Equal(2, center.ActiveBadgeCount);
        Assert.Equal("Message Center, 2 active diagnostics", center.MessageCenterAccessibleName);
        center.ShowErrorActivityCommand.Execute(null);
        center.ToggleDebugActivityCommand.Execute(null);
        center.OpenCommand.Execute(null);
        Assert.Equal(snapshot.ActiveDiagnostics.Count, center.ActiveBadgeCount);
        Assert.Equal("Message Center, 2 active diagnostics", center.MessageCenterAccessibleName);
        center.ShowWarningActivityCommand.Execute(null);
        center.ToggleDebugActivityCommand.Execute(null);
        Assert.Equal(2, center.ActiveBadgeCount);
        Assert.Same(snapshot, diagnostics.Current);
    }

    /// <summary>Filter changes replace the shared activity projection with the matching complete rows.</summary>
    [Fact]
    public void ActivityFilterChangesRefreshSharedProjection()
    {
        StubCatalog catalog = new();
        MessageRewriteEnvironment environment = new(ExternalProcessorEnvironmentState.Unavailable);
        SystemInformationService diagnostics = new("test", catalog, catalog, environment,
            new StubRuntimeProbe(), new StubClock());
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        MessageCenterViewModel center = new(() => text, diagnostics, environment,
            new CapturingDiagnosticsExporter(), new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        center.ReportExportFailure();
        IReadOnlyList<MessageCenterActivityItem> important = center.ActivityItems;
        MessageCenterActivityItem[] warnings = [.. important.Where(row => row.IsWarning)];
        // The export failure and the blocking catalog diagnostic are both errors.
        MessageCenterActivityItem[] expectedErrors = [.. important.Where(row => row.IsError)];
        Assert.Equal(2, expectedErrors.Length);
        Assert.NotEmpty(warnings);
        Assert.Same(important, center.ActivityItems);

        center.ShowErrorActivityCommand.Execute(null);

        Assert.Equal(expectedErrors, center.ActivityItems);
        IReadOnlyList<MessageCenterActivityItem> errors = center.ActivityItems;
        Assert.Same(errors, center.ActivityItems);
        Assert.True(center.HasActivityItems);
        Assert.False(center.HasNoActivityItems);
        center.ShowWarningActivityCommand.Execute(null);
        Assert.Equal(warnings, center.ActivityItems);
        center.ShowImportantActivityCommand.Execute(null);
        Assert.Equal(important, center.ActivityItems);
    }

    /// <summary>Local-state technical text uses the same existing Debug disclosure as activity.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SaveDiagnosticsStayInTooltipWhenDebugActivityIsExpanded(bool chinese)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        var notice = new LocalStateSaveNoticeViewModel(() => shell.Text, shell.MessageCenter);
        var changed = new List<string?>();
        notice.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        notice.ObserveSave(LocalStateSaveTarget.Preferences,
            new IOException("technical disk failure", unchecked((int)0x80070070)));
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new UnauthorizedAccessException("technical access failure"));
        string expectedTooltip = shell.Text.Format("LocalStateSaveAccessDeniedReason", shell.Text.LocalStateReportHistoryLabel)
            + Environment.NewLine + shell.Text.Format("LocalStateSaveStorageFullReason", shell.Text.LocalStatePreferencesLabel);

        Assert.True(notice.IsVisible);
        Assert.False(shell.MessageCenter.IsDebugActivityExpanded);
        Assert.Equal(expectedTooltip, notice.DetailToolTip);
        string expectedMessage = shell.Text.Format("LocalStateSaveAccessDeniedReason", shell.Text.LocalStateReportHistoryLabel);
        Assert.Equal(expectedMessage.Split('\n', 2)[1], notice.Detail);
        Assert.Equal(expectedMessage, notice.AccessibleStatus);
        Assert.DoesNotContain("technical", notice.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("technical", notice.AccessibleStatus, StringComparison.Ordinal);
        changed.Clear();

        shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);

        Assert.Equal(expectedMessage, notice.AccessibleStatus);
        Assert.DoesNotContain("technical", notice.Detail, StringComparison.Ordinal);
        Assert.Equal(shell.Text.Format("LocalStateSaveAccessDeniedReason", shell.Text.LocalStateReportHistoryLabel)
            + Environment.NewLine + "technical access failure" + Environment.NewLine
            + shell.Text.Format("LocalStateSaveStorageFullReason", shell.Text.LocalStatePreferencesLabel)
            + Environment.NewLine + "technical disk failure", notice.DetailToolTip);
        Assert.Contains("technical disk failure", notice.DetailToolTip, StringComparison.Ordinal);
        Assert.Contains(nameof(LocalStateSaveNoticeViewModel.Detail), changed);
        Assert.Contains(nameof(LocalStateSaveNoticeViewModel.DetailToolTip), changed);
        shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
        Assert.DoesNotContain("technical", notice.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("technical", notice.AccessibleStatus, StringComparison.Ordinal);
        Assert.Equal(expectedTooltip, notice.DetailToolTip);
        notice.Detach();
    }

    /// <summary>Redirected-folder messages match in both disclosure states and omit launch speculation.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void RedirectedSaveKeepsActionableCopyWithoutLaunchSpeculation(bool chinese, bool debug)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        if (debug)
        {
            shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
        }
        var notice = new LocalStateSaveNoticeViewModel(() => shell.Text, shell.MessageCenter);
        notice.ObserveSave(LocalStateSaveTarget.Preferences,
            new IOException("technical redirect failure", unchecked((int)0x8007112B)));

        Assert.Equal(debug ? shell.Text.LocalStateSaveRedirectedReason + Environment.NewLine + "technical redirect failure"
            : shell.Text.LocalStateSaveRedirectedReason, notice.DetailToolTip);
        Assert.Equal(shell.Text.LocalStateSaveRedirectedReason, notice.AccessibleStatus);
        Assert.DoesNotContain("technical", notice.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("usually", notice.DetailToolTip, StringComparison.Ordinal);
        Assert.False(notice.IsRetryAvailable);
        notice.ObserveSave(LocalStateSaveTarget.Preferences, null);
        Assert.Empty(notice.DetailToolTip);
        notice.Detach();
    }

    /// <summary>Unknown upstream diagnostic messages retain their original text and action.</summary>
    [Fact]
    public void UnknownSystemDiagnosticCopyFallsBackToUpstreamValues()
    {
        var diagnostic = new ActionableSystemDiagnostic("future.code", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Warning, "Upstream message", "Upstream action");
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            ShellTextResources text = ShellTextResources.For(language);
            // Preservation checks: these already pass before the rewrite and must keep both original values.
            Assert.Equal("Upstream message", text.GetSystemDiagnosticMessage(diagnostic));
            Assert.Equal("Upstream action", ShellTextResources.GetSystemDiagnosticAction(diagnostic));
        }
    }

    private sealed class MessageRewriteEnvironment(ExternalProcessorEnvironmentState state)
        : IExternalProcessorEnvironmentLoader
    {
        public ExternalProcessorEnvironmentStatus Current { get; set; } = new(state, 1, 1, 0, []);

        public IAsyncEnumerable<ExternalProcessorEnvironmentLoadUpdate> LoadAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
