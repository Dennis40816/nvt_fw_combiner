using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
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

    /// <summary>Active warning text is visible in System activity and follows the current snapshot.</summary>
    [AvaloniaTheory]
    [InlineData(false, ExternalProcessorEnvironmentState.LastKnownGood, false)]
    [InlineData(true, ExternalProcessorEnvironmentState.LastKnownGood, false)]
    [InlineData(false, ExternalProcessorEnvironmentState.Unavailable, false)]
    [InlineData(true, ExternalProcessorEnvironmentState.Unavailable, false)]
    [InlineData(false, ExternalProcessorEnvironmentState.LastKnownGood, true)]
    [InlineData(true, ExternalProcessorEnvironmentState.LastKnownGood, true)]
    [InlineData(false, ExternalProcessorEnvironmentState.Unavailable, true)]
    [InlineData(true, ExternalProcessorEnvironmentState.Unavailable, true)]
    public async Task ActiveWarningsAppearInDefaultActivityUntilResolved(
        bool chinese, ExternalProcessorEnvironmentState environmentState, bool dark)
    {
        var catalog = new SequencedCatalog(
            Result(CanonicalSupportMatrixCatalogState.LastKnownGood, Matrix("retained")),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix("current")));
        var environment = new MessageRewriteEnvironment(environmentState);
        var admission = new MessageRewriteAdmission();
        var diagnostics = new SystemInformationService("test", catalog, catalog, environment,
            new StubRuntimeProbe(), new StubClock(), admissionStatus: admission);
        ShellTextResources text = ShellTextResources.For(chinese
            ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var center = new MessageCenterViewModel(() => text, diagnostics, environment,
            new CapturingDiagnosticsExporter(), new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        string catalogMessage = chinese
            ? "目錄重新整理失敗。請檢查來源再按「重新整理」，目前仍使用先前可用的目錄。"
            : "Catalog refresh failed. Check its source and select Refresh while the previous catalog remains active.";
        string toolMessage = environmentState == ExternalProcessorEnvironmentState.LastKnownGood
            ? chinese
                ? "工具重新整理失敗。請檢查工具設定檔再按「重新整理」，目前仍使用先前可用的工具。"
                : "Tool refresh failed. Check tool configuration files and select Refresh while the previous tools remain active."
            : chinese
                ? "外部工具無法使用。請檢查工具設定檔，再按「重新整理」。"
                : "External tools are unavailable. Check their configuration files, then select Refresh.";
        string prebuiltMessage = chinese
            ? "未使用預建目錄。請修復或重新安裝套件，再重新啟動應用程式。"
            : "The prebuilt catalog is unused. Repair or reinstall the package, then restart the app.";
        string[] expected = [catalogMessage, toolMessage, prebuiltMessage];
        SystemInformationSnapshot snapshot = diagnostics.Current;

        center.OpenCommand.Execute(null);
        using TempWorkspace workspace = TempWorkspace.Create("message-center-copy");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1440, 900, dark, chinese);
        host.Shell.MessageCenter.OpenCommand.Execute(null);
        host.Render();
        MessageCenterModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<MessageCenterModal>());
        modal.DataContext = center;
        host.Render();
        string capture = $"message-center-{environmentState}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}";

        Assert.True(center.IsSystemInformationSelected);
        Assert.False(center.IsDebugActivityExpanded);
        foreach (string message in expected)
        {
            // The previous long copy cannot satisfy the exact row or rendered-title checks.
            MessageCenterActivityItem row = Assert.Single(center.ActivityItems, item => item.Title == message);
            Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == message);
            Assert.Equal(SystemActivitySeverity.Warning, row.Severity);
            Assert.Equal(chinese ? "警告" : "Warning", row.Status);
            Assert.Contains(message, row.AccessibleText, StringComparison.Ordinal);
        }
        // Button-label guards already pass before the rewrite and pin the actions named in the new copy.
        Assert.Equal(chinese ? "重新整理" : "Refresh",
            Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button.Command == center.RefreshCommand).Content);
        Assert.Equal(chinese ? "顯示 Debug 活動" : "Show Debug activity",
            Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button.Command == center.ToggleDebugActivityCommand).Content);
        host.Capture(capture + "-warnings");
        center.ShowWarningActivityCommand.Execute(null);
        Assert.All(center.ActivityItems, row => Assert.True(row.IsWarning));
        foreach (string message in expected)
        {
            Assert.Contains(center.ActivityItems, row => row.Title == message);
        }
        center.ShowErrorActivityCommand.Execute(null);
        Assert.DoesNotContain(center.ActivityItems, row => expected.Contains(row.Title, StringComparer.Ordinal));
        host.Render();
        // The old empty state has no filter guidance, so neither language matches this visible text.
        string emptyActivity = chinese ? "沒有符合此篩選條件的事件。請切換篩選條件查看其他事件。"
            : "No events match this filter. Change the filter to see other events.";
        Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == emptyActivity);
        host.Capture(capture + "-activity-empty");
        Assert.Same(snapshot, diagnostics.Current);

        environment.Current = environment.Current with { State = ExternalProcessorEnvironmentState.Current };
        admission.Current = null;
        _ = diagnostics.Refresh(reloadCatalog: true, TestContext.Current.CancellationToken);
        center.ShowImportantActivityCommand.Execute(null);
        Assert.DoesNotContain(center.ActivityItems, row => expected.Contains(row.Title, StringComparer.Ordinal));
        Assert.Equal(0, center.ActiveBadgeCount);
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
            new StubRuntimeProbe(), new StubClock(), admissionStatus: new MessageRewriteAdmission());
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        var center = new MessageCenterViewModel(() => text, diagnostics, environment,
            new CapturingDiagnosticsExporter(), new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        SystemInformationSnapshot snapshot = diagnostics.Current;

        Assert.Equal(3, snapshot.ActiveDiagnostics.Count);
        Assert.Equal(3, center.ActiveBadgeCount);
        Assert.Equal("Message Center, 3 active diagnostics", center.MessageCenterAccessibleName);
        center.ShowErrorActivityCommand.Execute(null);
        center.ToggleDebugActivityCommand.Execute(null);
        center.OpenCommand.Execute(null);
        Assert.Equal(snapshot.ActiveDiagnostics.Count, center.ActiveBadgeCount);
        Assert.Equal("Message Center, 3 active diagnostics", center.MessageCenterAccessibleName);
        center.ShowWarningActivityCommand.Execute(null);
        center.ToggleDebugActivityCommand.Execute(null);
        Assert.Equal(3, center.ActiveBadgeCount);
        Assert.Same(snapshot, diagnostics.Current);
    }

    /// <summary>Local-state technical text uses the same existing Debug disclosure as activity.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SaveDiagnosticsAreHiddenUntilDebugActivityIsExpanded(bool chinese)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        var notice = new LocalStateSaveNoticeViewModel(() => shell.Text, shell.MessageCenter);
        var changed = new List<string?>();
        notice.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        notice.ObserveSave(LocalStateSaveTarget.Preferences,
            new IOException("technical disk failure", unchecked((int)0x80070070)));
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new UnauthorizedAccessException("technical access failure"));
        string expectedTooltip = chinese
            ? "執行報告: 存取遭拒" + Environment.NewLine + "偏好設定: 磁碟空間不足"
            : "Run reports: access denied" + Environment.NewLine + "Preferences: the disk is full";

        Assert.True(notice.IsVisible);
        Assert.False(shell.MessageCenter.IsDebugActivityExpanded);
        Assert.Equal(expectedTooltip, notice.DetailToolTip);
        Assert.Equal(chinese ? "無法儲存：存取遭拒。目前的工作不受影響。"
            : "Could not save: access denied. Your current work is not affected.", notice.Detail);
        Assert.Equal((chinese ? "最近的工作未儲存" : "Recent work not saved") + " — " + notice.Detail,
            notice.AccessibleStatus);
        Assert.DoesNotContain("technical", notice.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("technical", notice.AccessibleStatus, StringComparison.Ordinal);
        changed.Clear();

        shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);

        Assert.Contains(chinese ? "診斷資訊：執行報告: technical access failure"
            : "Diagnostic: Run reports: technical access failure", notice.Detail, StringComparison.Ordinal);
        Assert.Contains("technical disk failure", notice.Detail, StringComparison.Ordinal);
        Assert.Contains(nameof(LocalStateSaveNoticeViewModel.Detail), changed);
        Assert.Contains(nameof(LocalStateSaveNoticeViewModel.DetailToolTip), changed);
        shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
        Assert.DoesNotContain("technical", notice.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("technical", notice.AccessibleStatus, StringComparison.Ordinal);
        Assert.Equal(expectedTooltip, notice.DetailToolTip);
        notice.Detach();
    }

    /// <summary>Redirected-folder context stays in the tooltip in both disclosure states and languages.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void RedirectedSaveExplainsPackagedLaunchOnlyInTooltip(bool chinese, bool debug)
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

        string help = chinese ? "（通常是從其他已封裝的 app 啟動 NFC）"
            : "(usually when NFC is launched from another packaged app)";
        string reason = debug ? "technical redirect failure" : chinese
            ? "Windows 轉向了 NFC 的本機狀態資料夾。請直接啟動 NFC"
            : "Windows redirected NFC's local state folder. Launch NFC directly";
        Assert.Equal((chinese ? "偏好設定: " : "Preferences: ") + reason + Environment.NewLine + help,
            notice.DetailToolTip);
        Assert.DoesNotContain(help, notice.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(help, notice.AccessibleStatus, StringComparison.Ordinal);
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

    private sealed class MessageRewriteAdmission : IBuiltInProfileAdmissionStatus
    {
        public BuiltInProfileAdmission? Current { get; set; } = new(BuiltInProfileAdmissionSource.Json);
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
