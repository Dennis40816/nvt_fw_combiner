using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Persistence;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>F08: a failed local-state save stays visible and retryable in the status row until a save succeeds.</summary>
public sealed class LocalStateSaveNoticeTests
{
    private const string NoticeHostName = "LocalStateSaveNoticeHost";
    private const string RetryButtonName = "LocalStateSaveRetryButton";
    private const string ReferenceCase = "golden/canonical/NT51923/standard-merge/gen-flash/" +
        "topology-unscoped/nt51923-gen-flash/inputs/";

    /// <summary>Preferences distinguish a missing/readable file from failed reads and clear on a later save.</summary>
    [AvaloniaTheory]
    [InlineData("missing")]
    [InlineData("readable")]
    [InlineData("corrupt")]
    [InlineData("unreadable")]
    public async Task PreferenceReadFailureShowsFileNameWithoutSaveRetry(string state)
    {
        using var workspace = TempWorkspace.Create("n131-preferences-read");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        if (state != "missing")
        {
            await ShellPreferenceFileStore.SaveAsync(files, files.PreferencesPath,
                ShellPreferenceSnapshot.Default, TestContext.Current.CancellationToken);
        }
        if (state == "corrupt")
        {
            File.WriteAllText(files.PreferencesPath, "{broken");
        }
        using FileStream? locked = state == "unreadable"
            ? new FileStream(files.PreferencesPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null;
        (ShellPreferenceSnapshot preferences, string? readError) = await ShellPreferenceFileStore.LoadAsync(files, files.PreferencesPath);
        Assert.Equal(ShellPreferenceSnapshot.Default, preferences);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, preferences, readError);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            LocalStateSaveNoticeViewModel notice = Notice(window);
            Assert.Equal(state is "corrupt" or "unreadable", notice.IsVisible);
            Assert.False(notice.IsRetryAvailable);
            Assert.False(notice.RetryCommand.CanExecute(null));
            Assert.False(window.FindControl<Button>(RetryButtonName)!.IsVisible);
            if (notice.IsVisible)
            {
                var shell = (MainWindowViewModel)window.DataContext!;
                Assert.Equal(shell.Text.GetLocalStateReadFailure(LocalStateSaveTarget.Preferences,
                    Path.GetFileName(files.PreferencesPath)), notice.AccessibleStatus);
                Assert.DoesNotContain(files.PreferencesPath, notice.AccessibleStatus, StringComparison.Ordinal);
                Assert.Equal(notice.AccessibleStatus, notice.DetailToolTip);
                shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
                Assert.Equal(notice.AccessibleStatus + Environment.NewLine + files.PreferencesPath + Environment.NewLine + files.ReadError(files.PreferencesPath), notice.DetailToolTip);
                Assert.Equal(files.ReadError(files.PreferencesPath), readError);
                Assert.DoesNotContain(readError!, notice.AccessibleStatus, StringComparison.Ordinal);
                Assert.True(shell.MessageCenter.IsDebugActivityExpanded);
                Assert.Equal(notice.AccessibleStatus,
                    AutomationProperties.GetHelpText(window.FindControl<Border>(NoticeHostName)!));
                Assert.False(notice.IsRetryAvailable);
                Assert.False(notice.RetryCommand.CanExecute(null));
                shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
                Assert.Equal(notice.AccessibleStatus, notice.DetailToolTip);
                locked?.Dispose();
                shell.ExpandInputDetailsByDefault = true;
                await WaitUntilAsync(() => !notice.IsVisible);
            }
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>History distinguishes a missing/readable file from failed reads and clears on a later save.</summary>
    [AvaloniaTheory]
    [InlineData("missing")]
    [InlineData("readable")]
    [InlineData("corrupt")]
    [InlineData("unreadable")]
    public async Task HistoryReadFailureShowsFileNameWithoutSaveRetry(string state)
    {
        using var workspace = TempWorkspace.Create("n131-history-read");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        if (state != "missing")
        {
            await ReportHistoryFileStore.SaveAsync(files, files.HistoryPath, [], TestContext.Current.CancellationToken);
        }
        if (state == "corrupt")
        {
            File.WriteAllText(files.HistoryPath, "{broken");
        }
        using FileStream? locked = state == "unreadable"
            ? new FileStream(files.HistoryPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null;
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            await ReportHistoryCoordinator(window).WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            var shell = (MainWindowViewModel)window.DataContext!;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            Assert.Empty(shell.Reports.ReportHistoryEntries);
            Assert.Equal(state is "corrupt" or "unreadable", notice.IsVisible);
            Assert.False(notice.IsRetryAvailable);
            Assert.False(notice.RetryCommand.CanExecute(null));
            Assert.False(window.FindControl<Button>(RetryButtonName)!.IsVisible);
            if (notice.IsVisible)
            {
                Assert.Equal(shell.Text.GetLocalStateReadFailure(LocalStateSaveTarget.ReportHistory,
                    Path.GetFileName(files.HistoryPath)), notice.AccessibleStatus);
                Assert.DoesNotContain(files.HistoryPath, notice.AccessibleStatus, StringComparison.Ordinal);
                Assert.Equal(notice.AccessibleStatus, notice.DetailToolTip);
                shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
                Assert.Equal(notice.AccessibleStatus + Environment.NewLine + files.HistoryPath + Environment.NewLine + files.ReadError(files.HistoryPath), notice.DetailToolTip);
                Assert.DoesNotContain(files.ReadError(files.HistoryPath), notice.AccessibleStatus, StringComparison.Ordinal);
                Assert.True(shell.MessageCenter.IsDebugActivityExpanded);
                Assert.Equal(notice.AccessibleStatus,
                    AutomationProperties.GetHelpText(window.FindControl<Border>(NoticeHostName)!));
                Assert.False(notice.IsRetryAvailable);
                Assert.False(notice.RetryCommand.CanExecute(null));
                shell.MessageCenter.ToggleDebugActivityCommand.Execute(null);
                Assert.Equal(notice.AccessibleStatus, notice.DetailToolTip);
                locked?.Dispose();
                shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "recovered"), "recovered.json");
                await WaitUntilAsync(() => !notice.IsVisible);
            }
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>A history file that was only briefly unreadable keeps its saved reports.</summary>
    [AvaloniaFact]
    public async Task UnreadHistoryIsNotReplacedByTheEmptyFallback()
    {
        using var workspace = TempWorkspace.Create("history-read-keeps-file");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        await ReportHistoryFileStore.SaveAsync(files, files.HistoryPath,
            [new ReportHistorySnapshot("seed.json", ReportJsonSamples.Succeeded(runId: "seed"), string.Empty, null)],
            TestContext.Current.CancellationToken);
        byte[] saved = await File.ReadAllBytesAsync(files.HistoryPath, TestContext.Current.CancellationToken);
        using var locked = new FileStream(files.HistoryPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            await locked.DisposeAsync();
            ((MainWindowViewModel)window.DataContext!).Reports.LoadReportError("Startup", "No report.", "report-startup");
            await ReportHistoryCoordinator(window).WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
            // A write can still be under way when the file is released, so none may be attempted.
            Assert.Equal(1, files.Completed(files.HistoryPath));
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }

        Assert.Equal(saved, await File.ReadAllBytesAsync(files.HistoryPath, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// A failed preference save shows the notice without blocking the shell; a failed retry keeps it, a
    /// successful retry through the same coordinator removes it and persists the latest preferences.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedSaveStaysVisibleUntilRetrySucceeds(bool chinese)
    {
        using var workspace = TempWorkspace.Create("f08-save-notice-retry");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default)
        { Width = 1280, Height = 860 };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            if (chinese)
            {
                shell.SelectedLanguage = "Traditional Chinese";
                await WaitUntilAsync(() => files.Completed(files.PreferencesPath) >= 1);
            }
            List<bool> notifiedOnUiThread = [];
            int publications = 0;
            notice.PropertyChanged += (_, e) =>
            {
                notifiedOnUiThread.Add(Dispatcher.UIThread.CheckAccess());
                if (e.PropertyName == nameof(LocalStateSaveNoticeViewModel.IsVisible))
                {
                    publications++;
                }
            };
            Border host = window.FindControl<Border>(NoticeHostName)!;
            Button retry = window.FindControl<Button>(RetryButtonName)!;
            Assert.False(notice.IsVisible);
            Assert.False(host.IsVisible);

            string rawError = $"Access to the path '{files.PreferencesPath}' is denied.";
            files.Fail(files.PreferencesPath, () => new UnauthorizedAccessException(rawError));
            shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
            await WaitUntilAsync(() => notice.IsVisible);
            window.UpdateLayout();

            Assert.True(host.IsEffectivelyVisible);
            Assert.Equal(chinese ? "寫入遭拒。" : "Write access denied.", notice.Title);
            Assert.Equal(
                Detail(shell.Text.LocalStateSaveAccessDeniedReason,
                    (chinese ? "檔案：" : "File: ") + Path.GetFileName(files.PreferencesPath)),
                notice.Detail);
            Assert.Equal(
                notice.AccessibleStatus + Environment.NewLine + rawError,
                notice.DetailToolTip);
            Assert.Equal($"{notice.Title}\n{notice.Detail}", notice.AccessibleStatus);
            Assert.Equal(notice.AccessibleStatus, AutomationProperties.GetName(host));
            Assert.True(shell.MessageCenter.IsDebugActivityExpanded);
            Assert.DoesNotContain(files.PreferencesPath, notice.AccessibleStatus, StringComparison.Ordinal);
            Assert.DoesNotContain(rawError, notice.AccessibleStatus, StringComparison.Ordinal);
            Assert.Equal(notice.AccessibleStatus, AutomationProperties.GetHelpText(host));
            Assert.Equal(chinese ? "重試" : "Retry", AutomationProperties.GetName(retry));
            Assert.Equal(chinese ? "重試" : "Retry", ToolTip.GetTip(retry));
            Assert.Equal(chinese ? "重試" : "Retry", Assert.Single(retry.GetVisualDescendants().OfType<TextBlock>()).Text);
            Assert.True(retry.IsEffectivelyEnabled);
            Assert.True(window.FindControl<Grid>("ShellInteractionHost")!.IsEnabled);
            Assert.True(shell.ShowMergeCommand.CanExecute(null));

            // Enter on the focused icon button retries; the save fails again and the notice stays.
            int attempts = files.Completed(files.PreferencesPath);
            int published = publications;
            Assert.True(retry.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            await WaitUntilAsync(() => files.Completed(files.PreferencesPath) > attempts && publications > published);
            Assert.True(notice.IsVisible);
            Assert.True(host.IsEffectivelyVisible);
            Assert.True(retry.IsEffectivelyEnabled);

            // Space retries again; this time the same coordinator saves the latest snapshot and the notice clears.
            files.Fail(files.PreferencesPath, null);
            Assert.True(retry.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            await WaitUntilAsync(() => !notice.IsVisible);
            Assert.False(host.IsVisible);
            Assert.Equal(string.Empty, notice.Detail);
            Assert.False(notice.RetryCommand.CanExecute(null));
            ShellPreferenceSnapshot persisted = (await ShellPreferenceFileStore.LoadAsync(files, files.PreferencesPath)).Snapshot;
            Assert.Equal(shell.ExportShellPreferences(), persisted);
            Assert.NotEmpty(notifiedOnUiThread);
            Assert.All(notifiedOnUiThread, Assert.True);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>
    /// The next automatic save of a failed state clears that state only; the notice follows the latest
    /// unresolved reason and disappears when every failed state has saved.
    /// </summary>
    [AvaloniaFact]
    public async Task NextAutomaticSaveClearsOnlyItsOwnFailure()
    {
        using var workspace = TempWorkspace.Create("f08-save-notice-automatic");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            Border host = window.FindControl<Border>(NoticeHostName)!;

            files.Fail(files.HistoryPath, static () => new IOException("synthetic disk full", unchecked((int)0x80070070)));
            shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "first"), "first.json");
            await WaitUntilAsync(() => notice.IsVisible);
            ShellTextResources english = shell.Text;
            Assert.Equal(Detail(english.LocalStateSaveStorageFullReason,
                $"{english.FileLabel}: {Path.GetFileName(files.HistoryPath)}"), notice.Detail);
            Assert.Equal(notice.AccessibleStatus + Environment.NewLine + "synthetic disk full", notice.DetailToolTip);

            files.Fail(files.PreferencesPath, static () => new IOException("synthetic in use", unchecked((int)0x80070020)));
            shell.IsReducedMotionEnabled = !shell.IsReducedMotionEnabled;
            await WaitUntilAsync(() => notice.DetailToolTip.Contains(Path.GetFileName(files.PreferencesPath), StringComparison.Ordinal));
            Assert.Equal(Detail(english.LocalStateSaveFileInUseReason,
                $"{english.FileLabel}: {Path.GetFileName(files.PreferencesPath)}"), notice.Detail);
            Assert.Equal(
                english.Format("LocalStateSaveStorageFullReason", $"{english.FileLabel}: {Path.GetFileName(files.HistoryPath)}")
                    + Environment.NewLine + "synthetic disk full" + Environment.NewLine
                    + notice.AccessibleStatus + Environment.NewLine + "synthetic in use",
                notice.DetailToolTip);

            files.Fail(files.HistoryPath, null);
            shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "second"), "second.json");
            await WaitUntilAsync(() => !notice.DetailToolTip.Contains(Path.GetFileName(files.HistoryPath), StringComparison.Ordinal));
            Assert.True(notice.IsVisible);
            Assert.Equal(notice.AccessibleStatus + Environment.NewLine + "synthetic in use", notice.DetailToolTip);
            Assert.Equal(Detail(english.LocalStateSaveFileInUseReason,
                $"{english.FileLabel}: {Path.GetFileName(files.PreferencesPath)}"), notice.Detail);

            // A language change while the notice is shown relocalizes it through the window's Text relay. It comes
            // after the history has saved: the change also saves the history again, and while that save still
            // failed it could finish after the preference failure and become the latest reason.
            shell.SelectedLanguage = "Traditional Chinese";
            await WaitUntilAsync(() => notice.Title == "檔案使用中。");
            Assert.Equal(Detail(shell.Text.LocalStateSaveFileInUseReason,
                $"檔案：{Path.GetFileName(files.PreferencesPath)}"),
                notice.Detail);
            Assert.Equal(notice.AccessibleStatus + Environment.NewLine + "synthetic in use", notice.DetailToolTip);
            Assert.Equal(notice.AccessibleStatus, AutomationProperties.GetName(host));
            Assert.Equal("重試", AutomationProperties.GetName(window.FindControl<Button>(RetryButtonName)!));

            files.Fail(files.PreferencesPath, null);
            shell.IsReducedMotionEnabled = !shell.IsReducedMotionEnabled;
            await WaitUntilAsync(() => !notice.IsVisible);
            Assert.False(host.IsVisible);
            // Relocalization can still queue another history save after the notice clears. Finish both the
            // report publication and its queued write before reading the file.
            await (shell.Reports.RelocalizationTask ?? Task.CompletedTask)
                .WaitAsync(TestContext.Current.CancellationToken);
            await ReportHistoryCoordinator(window).WaitForIdleAsync()
                .WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, (await ReportHistoryFileStore.LoadAsync(files, files.HistoryPath, CancellationToken.None)).Snapshots.Count);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>
    /// A Retry whose in-flight write is superseded by a newer snapshot reports nothing, even when that write ignores
    /// the cancellation and succeeds: the notice stays until the latest snapshot is saved.
    /// </summary>
    [AvaloniaFact]
    public async Task SupersededRetryThatStillSucceedsKeepsNoticeUntilLatestSnapshotSaves()
    {
        using var workspace = TempWorkspace.Create("f08-save-notice-superseded");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        WriteHold? retryWrite = null;
        WriteHold? latestWrite = null;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            Border host = window.FindControl<Border>(NoticeHostName)!;
            files.Fail(files.PreferencesPath, static () => new UnauthorizedAccessException("synthetic access denied"));
            shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
            await WaitUntilAsync(() => notice.IsVisible);
            ShellPreferenceSnapshot retried = shell.ExportShellPreferences();

            // Retry starts a write that ignores its cancellation; a newer preference change then supersedes it.
            files.Fail(files.PreferencesPath, null);
            retryWrite = files.HoldNextWrite(files.PreferencesPath, ignoresCancellation: true);
            notice.RetryCommand.Execute(null);
            await retryWrite.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            latestWrite = files.HoldNextWrite(files.PreferencesPath);
            shell.IsReducedMotionEnabled = !shell.IsReducedMotionEnabled;
            ShellPreferenceSnapshot latest = shell.ExportShellPreferences();
            Assert.NotEqual(retried, latest);

            // The superseded write still succeeds, yet the latest snapshot is unsaved, so the notice stays.
            retryWrite.Released.SetResult();
            await latestWrite.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(retried, (await ShellPreferenceFileStore.LoadAsync(files, files.PreferencesPath)).Snapshot);
            Assert.True(notice.IsVisible);
            Assert.True(host.IsVisible);

            latestWrite.Released.SetResult();
            await WaitUntilAsync(() => !notice.IsVisible);
            Assert.False(host.IsVisible);
            Assert.Equal(latest, (await ShellPreferenceFileStore.LoadAsync(files, files.PreferencesPath)).Snapshot);
        }
        finally
        {
            // A failed assertion must not leave a held write stalling the close flush.
            _ = retryWrite?.Released.TrySetResult();
            _ = latestWrite?.Released.TrySetResult();
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>
    /// Independent review finding F-1 (P1) on the supersession fix itself: the coordinator can already own a save
    /// as latest and report it, yet that report only reaches the notice after an <c>await</c> back to the UI
    /// thread. A newer snapshot queued in that gap must still make the earlier, already-terminal success stale:
    /// the notice keeps the original failure until the newer snapshot's own save finishes.
    /// </summary>
    /// <remarks>
    /// Independent review finding F-3 (P2) on the first version of this test: a fixed sleep cannot prove A's
    /// coordinator-level report already ran before B is queued. Under a slow background, B could queue first,
    /// which would make the coordinator's own (already-fixed, 9f9d7f837) supersession check reject A instead --
    /// keeping the notice correct for an unrelated reason and letting this test pass even against the pre-F-1
    /// coordinator. This version blocks synchronously (never <c>await</c>, so the dispatcher queue stays
    /// untouched) on the shell-preference coordinator's own <c>WaitForIdleAsync()</c>, which by construction
    /// completes only once A's whole <c>PersistAfterAsync</c> -- the isLatest check and the report to
    /// <c>PostLocalStateSaveOutcome</c> included -- has already run. B is queued only after that wait returns.
    /// </remarks>
    [AvaloniaFact]
    public async Task StaleSuccessDeliveredAfterNewerSnapshotQueuedDoesNotClearNotice()
    {
        using var workspace = TempWorkspace.Create("f08-save-notice-stale-outcome");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        LatestSnapshotPersistenceCoordinator<ShellPreferenceSnapshot> coordinator = ShellPreferenceCoordinator(window);
        WriteHold? latestWrite = null;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            Border host = window.FindControl<Border>(NoticeHostName)!;
            files.Fail(files.PreferencesPath, static () => new UnauthorizedAccessException("synthetic access denied"));
            shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
            await WaitUntilAsync(() => notice.IsVisible);

            // A succeeds on an unheld write. Block (never `await`) on the coordinator's own idle signal: this is
            // provably waiting for A's coordinator-level report -- including the isLatest check and the post to
            // the UI thread -- to have already run, not merely for the underlying write to finish. An `await`
            // here would let this headless test host drain the dispatcher queue in the background and apply A's
            // outcome before B is even queued, which is exactly the gap this test needs to hold open.
            files.Fail(files.PreferencesPath, null);
            shell.IsReducedMotionEnabled = !shell.IsReducedMotionEnabled;
            ShellPreferenceSnapshot a = shell.ExportShellPreferences();
            bool aReported = coordinator.WaitForIdleAsync().Wait(TimeSpan.FromSeconds(10));
            Assert.True(aReported, "Timed out waiting for A's coordinator-level report.");

            // B is queued, and held, only now: strictly after A's own report already ran, proven above rather
            // than assumed from elapsed time.
            latestWrite = files.HoldNextWrite(files.PreferencesPath);
            shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
            ShellPreferenceSnapshot latest = shell.ExportShellPreferences();
            Assert.NotEqual(a, latest);

            // Draining the dispatcher now applies A's outcome. It must be recognized as stale and discarded: the
            // original failure stays, even though the access-denied write itself never ran again.
            Dispatcher.UIThread.RunJobs();
            Assert.True(notice.IsVisible, $"Detail='{notice.Detail}', ToolTip='{notice.DetailToolTip}'");
            Assert.True(host.IsVisible);
            Assert.Equal(notice.AccessibleStatus + Environment.NewLine + "synthetic access denied", notice.DetailToolTip);
            Assert.Equal(a, (await ShellPreferenceFileStore.LoadAsync(files, files.PreferencesPath)).Snapshot);

            await latestWrite.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            latestWrite.Released.SetResult();
            await WaitUntilAsync(() => !notice.IsVisible);
            Assert.False(host.IsVisible);
            Assert.Equal(latest, (await ShellPreferenceFileStore.LoadAsync(files, files.PreferencesPath)).Snapshot);
        }
        finally
        {
            // A failed assertion must not leave a held write stalling the close flush.
            _ = latestWrite?.Released.TrySetResult();
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>Once the window is disposed, a later save outcome and Retry no longer change the notice.</summary>
    [AvaloniaFact]
    public async Task DisposedWindowIgnoresLaterSaveOutcomes()
    {
        using var workspace = TempWorkspace.Create("f08-save-notice-dispose");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        LocalStateSaveNoticeViewModel notice = Notice(window);
        int changes = 0;
        notice.PropertyChanged += (_, _) => changes++;
        files.Fail(files.PreferencesPath, static () => new UnauthorizedAccessException("late failure"));
        WriteHold late = files.HoldNextWrite(files.PreferencesPath);
        shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
        await late.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        window.Dispose();
        late.Released.SetResult();
        await WaitUntilAsync(() => files.Completed(files.PreferencesPath) == 1);
        // A disposed window no longer admits a preference save from its former view model.
        files.Fail(files.PreferencesPath, null);
        WriteHold next = files.HoldNextWrite(files.PreferencesPath);
        shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
        Dispatcher.UIThread.RunJobs();

        Assert.False(notice.IsVisible);
        Assert.Equal(0, changes);
        Assert.False(notice.RetryCommand.CanExecute(null));
        Assert.False(next.Started.Task.IsCompleted);
        Assert.Equal(1, files.Completed(files.PreferencesPath));
        Dispatcher.UIThread.RunJobs();
        Assert.False(notice.IsVisible);
        Assert.Equal(0, changes);
    }

    /// <summary>
    /// The notice keeps the approved reference hierarchy in the Merge page status row: warning strip aligned
    /// with the content, icon, bold title, separator, readable detail and a Core text Retry with the
    /// reference refresh glyph and hover state, with the startup status row's geometry and 13 px text; both
    /// status rows stack without overlap.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task NoticeMatchesApprovedStatusRowGeometry(bool dark, bool chinese)
    {
        string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        using var workspace = TempWorkspace.Create("f08-save-notice-visual");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(ReferenceMergeLaunch(), StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default)
        { Width = 1440, Height = 1100 };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            Border preloadHost = window.FindControl<Border>("OptionalPreloadStatusHost")!;
            var preload = (ShellPreloadSession)preloadHost.DataContext!;
            await WaitUntilAsync(() => !preload.HasOptionalStatus &&
                window.FindControl<Grid>("ShellInteractionHost")!.IsEnabled, TimeSpan.FromSeconds(45));
            int saved = 0;
            if (dark)
            {
                shell.SelectedTheme = "Dark";
                await WaitUntilAsync(() => files.Completed(files.PreferencesPath) > saved);
                saved = files.Completed(files.PreferencesPath);
            }
            if (chinese)
            {
                shell.SelectedLanguage = "Traditional Chinese";
                await WaitUntilAsync(() => files.Completed(files.PreferencesPath) > saved);
            }
            files.Fail(files.PreferencesPath, static () => new UnauthorizedAccessException("synthetic access denied"));
            shell.IsReducedMotionEnabled = !shell.IsReducedMotionEnabled;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            await WaitUntilAsync(() => notice.IsVisible);
            Render(window);

            Border host = window.FindControl<Border>(NoticeHostName)!;
            Button retry = window.FindControl<Button>(RetryButtonName)!;
            retry.Classes.Add("reducedMotion");
            Rect strip = Bounds(host, window);
            ContentControl page = window.FindControl<ContentControl>("MergePageHost")!;
            Assert.True(page.IsEffectivelyVisible);
            Rect content = Bounds(page, window);
            Assert.True(content.Width > 0 && content.Height > 0);
            Assert.Equal(preloadHost.Margin, host.Margin);
            Assert.Equal(preloadHost.Padding, host.Padding);
            Assert.Equal(preloadHost.BorderThickness, host.BorderThickness);
            Assert.Equal(preloadHost.CornerRadius, host.CornerRadius);
            Assert.Equal(content.Left, strip.Left, tolerance: 1);
            Assert.Equal(content.Right, strip.Right, tolerance: 1);
            Assert.Equal(window.Bounds.Width - 28, strip.Right, tolerance: 1);
            Assert.Equal(window.Bounds.Height - 12, strip.Bottom, tolerance: 1);
            Assert.True(content.Bottom <= strip.Top + 0.5, $"{content} overlaps {strip}");
            double contentHeight = strip.Height - host.Padding.Top - host.Padding.Bottom -
                host.BorderThickness.Top - host.BorderThickness.Bottom;
            double controlHeight = Assert.IsType<double>(retry.FindResource("NfcControlHeight"));
            AssertBrush(host, host.Background, "NfcWarningSurfaceBrush");
            AssertBrush(host, host.BorderBrush, "NfcToolWarningBorderBrush");

            TextBlock[] texts = [.. host.GetVisualDescendants().OfType<TextBlock>()
                .Where(block => block.FindAncestorOfType<Button>() is null)];
            TextBlock title = Assert.Single(texts, block => block.Text == notice.Title);
            TextBlock separator = Assert.Single(texts, block => block.Text == "·");
            TextBlock detail = Assert.Single(texts, block => block.Text == notice.Detail);
            // The strip is as tall as its tallest part: the button, or the two-line detail where the font is taller.
            Assert.Equal(Math.Max(controlHeight, detail.Bounds.Height), contentHeight, tolerance: 1);
            Assert.True(contentHeight <= 35, $"The strip grew to {contentHeight}; it was 34 on 1.3.x.");
            Assert.All(texts, block => Assert.Equal(13, block.FontSize));
            Assert.Equal(FontWeight.Bold, title.FontWeight);
            // The reference sets the title, separator and detail in one amber warning text colour.
            foreach (TextBlock part in new[] { title, separator, detail })
            {
                AssertBrush(part, part.Foreground, "NfcWarningTextMutedBrush");
                AssertContrast(part.Foreground, host.Background, minimum: 4.5);
            }
            Assert.Equal(TextTrimming.None, detail.TextTrimming);
            Assert.Equal(TextWrapping.Wrap, detail.TextWrapping);
            Assert.Equal(notice.DetailToolTip, ToolTip.GetTip(detail));
            Panel icon = Assert.Single(host.GetVisualDescendants().OfType<Panel>(),
                panel => panel.Children.Count == 2 && panel.Children.All(static child => child is ShapePath));
            Control[] ordered = [icon, title, separator, detail, retry];
            for (int index = 1; index < ordered.Length; index++)
            {
                Assert.True(Bounds(ordered[index - 1], window).Right <= Bounds(ordered[index], window).Left + 0.5,
                    $"{ordered[index - 1].GetType().Name} overlaps {ordered[index].GetType().Name}");
            }
            foreach (Control part in ordered)
            {
                Assert.Equal(strip.Center.Y, Bounds(part, window).Center.Y, tolerance: 1);
            }
            Assert.Equal(strip.Right - host.BorderThickness.Right - host.Padding.Right, Bounds(retry, window).Right, tolerance: 1);
            Assert.True(retry.Bounds.Width > 34);
            Assert.Equal(controlHeight, retry.Bounds.Height, tolerance: 1);
            Border retryPresenter = XamlControlStyleContractTests.CoreButtonFrame(retry);
            Assert.Equal(Assert.IsType<CornerRadius>(retry.FindResource("NfcPillCornerRadius")), retryPresenter.CornerRadius);
            TextBlock retryText = Assert.Single(retry.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(notice.RetryLabel, retryText.Text);
            ShapePath refresh = Assert.Single(retry.GetVisualDescendants().OfType<ShapePath>());
            Assert.Equal(
                Assert.IsType<ISolidColorBrush>(retry.Foreground, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(refresh.Stroke, exactMatch: false).Color);
            AssertApprovedRefreshGlyph(refresh);
            Assert.True(Bounds(refresh, window).Right <= Bounds(retryText, window).Left);
            Assert.True(TextExtent(retryText, window).Right <= Bounds(retry, window).Right);
            // Sample the 16 px glyph area and the 18 px warning icon.
            Assert.True(CountInkPixels(window, refresh, inset: 0) >= 20, "The Retry icon did not render.");
            Assert.True(CountInkPixels(window, icon, inset: 1) >= 20, "The warning icon did not render.");
            Save(chinese ? "zh" : "en", dark ? "dark" : "light", "single");

            // Core's text role retains the full Retry label, accent hover frame and icon.
            // The bilingual tooltip stays beside the button so hover persists while it is open.
            window.MouseMove(new Point(4, 4), RawInputModifiers.None);
            window.MouseMove(Bounds(retry, window).Center, RawInputModifiers.None);
            await WaitUntilAsync(() => ToolTip.GetIsOpen(retry), TimeSpan.FromSeconds(5));
            Render(window);
            Assert.True(retry.IsPointerOver);
            AssertBrush(retry, retryPresenter.Background, "Nvt.Button.Accent.HoverFillBrush");
            AssertBrush(retry, retryPresenter.BorderBrush, "Nvt.Button.Accent.HoverBorderBrush");
            AssertBrush(retry, refresh.Stroke, "NfcAccentStrongBrush");
            Assert.Equal(chinese ? "重試" : "Retry", ToolTip.GetTip(retry));
            Assert.Equal(chinese ? "重試" : "Retry", Assert.Single(retry.GetVisualDescendants().OfType<TextBlock>()).Text);
            ToolTip tip = AssertRetryTooltipBesideButton(window, retry, host);
            await WaitUntilAsync(() =>
            {
                Render(window);
                return tip.Opacity >= 1;
            });
            Assert.True(retry.IsPointerOver);
            Save(chinese ? "zh" : "en", dark ? "dark" : "light", "hover");
            window.MouseMove(new Point(4, 4), RawInputModifiers.None);
            await WaitUntilAsync(() => !retry.IsPointerOver);
            AssertBrush(retry, refresh.Stroke, "NfcAccentBrush");

            // With the startup status also present, both rows stack in the same status area without overlap.
            preloadHost.IsVisible = true;
            Render(window);
            Rect stackedNotice = Bounds(host, window);
            Rect stackedPreload = Bounds(preloadHost, window);
            Assert.True(stackedNotice.Bottom + host.Margin.Bottom <= stackedPreload.Top + 0.5);
            Assert.Equal(stackedNotice.Left, stackedPreload.Left, tolerance: 1);
            Assert.Equal(stackedNotice.Width, stackedPreload.Width, tolerance: 1);
            Assert.Equal(window.Bounds.Height - 12, stackedPreload.Bottom, tolerance: 1);
            Save(chinese ? "zh" : "en", dark ? "dark" : "light", "stacked");

            // Every failure keeps the facts at the same x even when the headline changes length.
            double factsLeft = Bounds(detail, window).Left;
            Exception[] failures =
            [
                new UnauthorizedAccessException("denied"),
                new IOException("full", unchecked((int)0x80070070)),
                new IOException("in use", unchecked((int)0x80070020)),
                new ReportHistoryPersistenceException(ReportHistoryPersistenceFailure.EntryTooLargeToPersist, "large"),
                new IOException("unknown"),
                new IOException("redirected", unchecked((int)0x8007112B)),
            ];
            foreach (Exception failure in failures)
            {
                notice.ObserveSave(LocalStateSaveTarget.ReportHistory, failure);
                Render(window);
                Assert.Equal(factsLeft, Bounds(detail, window).Left, tolerance: 1);
                Assert.True(title.TextLayout.Height <= title.Bounds.Height + 1);
                Assert.True(detail.TextLayout.Height <= detail.Bounds.Height + 1);
                Assert.Equal(notice.DetailToolTip, ToolTip.GetTip(detail));
            }
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }

        void Save(string language, string theme, string state)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                return;
            }

            Render(window);
            _ = Directory.CreateDirectory(outputDirectory);
            using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
            Assert.NotNull(frame);
            frame.SavePng(System.IO.Path.Combine(outputDirectory, $"f08-save-failure-{theme}-{language}-{state}.png"));
        }
    }

    /// <summary>
    /// Owner decision 42 at the supported window sizes in both languages: with the longest detail sentence the
    /// Retry tooltip opens beside the button inside the strip, clear of the status text and the composition rail,
    /// and the hover state persists while it is open.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(980, 640, false)]
    [InlineData(980, 640, true)]
    [InlineData(1280, 800, false)]
    [InlineData(1280, 800, true)]
    [InlineData(1920, 1080, false)]
    [InlineData(1920, 1080, true)]
    public async Task RetryTooltipStaysClearOfStatusTextAndRail(double width, double height, bool chinese)
    {
        using var workspace = TempWorkspace.Create("f08-save-notice-tooltip");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(ReferenceMergeLaunch(), StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default)
        { Width = width, Height = height };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            var preload = (ShellPreloadSession)window.FindControl<Border>("OptionalPreloadStatusHost")!.DataContext!;
            await WaitUntilAsync(() => !preload.HasOptionalStatus &&
                window.FindControl<Grid>("ShellInteractionHost")!.IsEnabled, TimeSpan.FromSeconds(45));
            if (chinese)
            {
                shell.SelectedLanguage = "Traditional Chinese";
                await WaitUntilAsync(() => files.Completed(files.PreferencesPath) >= 1);
            }

            // A language change also saves the history again. Let that save report and deliver its outcome now: a
            // success that arrived after the injection below would clear the injected failure and hide the notice.
            await ReportHistoryCoordinator(window).WaitForIdleAsync()
                .WaitAsync(TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();

            // Layout only: present the longest detail sentence, the report-history size failure, directly.
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new ReportHistoryPersistenceException(
                ReportHistoryPersistenceFailure.EntryTooLargeToPersist, "synthetic too large"));
            Render(window);
            Border host = window.FindControl<Border>(NoticeHostName)!;
            Button retry = window.FindControl<Button>(RetryButtonName)!;
            Assert.True(host.IsEffectivelyVisible);
            Assert.True(window.BuildPart<Button>("Merge", "BuildButton").IsEffectivelyVisible);
            Assert.Equal(new Size(width, height), window.Bounds.Size);

            window.MouseMove(new Point(4, 4), RawInputModifiers.None);
            Point pointer = Bounds(retry, window).Center;
            window.MouseMove(pointer, RawInputModifiers.None);
            try
            {
                await WaitUntilAsync(() => ToolTip.GetIsOpen(retry), TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException exception) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
            {
                var hit = window.InputHitTest(pointer) as Visual;
                throw new TimeoutException(
                    $"Retry tooltip did not open within five seconds. Pointer={pointer}; hit={hit}; " +
                    $"hit ancestors={PointerHitDescription.Ancestors(hit)}; " +
                    // Not Bounds(): it throws for a detached button, which would replace this message.
                    $"button origin={retry.TranslatePoint(new Point(), window)}; size={retry.Bounds.Size}; " +
                    $"pointer over={retry.IsPointerOver}; " +
                    $"visible={retry.IsEffectivelyVisible}; enabled={retry.IsEffectivelyEnabled}; " +
                    $"hit-test visible={retry.IsHitTestVisible}; focused={retry.IsFocused}; " +
                    $"service enabled={ToolTip.GetServiceEnabled(retry)}; open={ToolTip.GetIsOpen(retry)}; " +
                    $"show delay={ToolTip.GetShowDelay(retry)}; tip='{ToolTip.GetTip(retry)}'; " +
                    $"notice visible={notice.IsVisible}; preload status={preload.HasOptionalStatus}.", exception);
            }
            Render(window);
            Assert.True(retry.IsPointerOver);
            ToolTip tip = AssertRetryTooltipBesideButton(window, retry, host);
            await WaitUntilAsync(() =>
            {
                Render(window);
                return tip.Opacity >= 1;
            });
            Assert.True(retry.IsPointerOver);
            SaveFrame(window, $"f08-save-failure-tooltip-{width:0}x{height:0}-{(chinese ? "zh" : "en")}.png");
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>
    /// The coordinator reports finished and failed saves in queue order and never a superseded one, including an
    /// in-flight write that ignores its cancellation and finishes after a newer snapshot was queued.
    /// </summary>
    [Fact]
    public async Task CoordinatorReportsTerminalSavesButNotSupersededOnes()
    {
        TaskCompletionSource firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> saved = [];
        List<string> outcomes = [];
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            async (snapshot, _) =>
            {
                lock (saved)
                {
                    saved.Add(snapshot);
                }

                if (snapshot == "first")
                {
                    firstStarted.SetResult();
                    // The write ignores its cancellation and finishes after it was superseded.
                    await releaseFirst.Task;
                }
                else if (snapshot == "failed")
                {
                    throw new IOException("synthetic failure");
                }
            },
            static snapshot => snapshot,
            (failure, _) =>
            {
                lock (outcomes)
                {
                    outcomes.Add(failure?.Message ?? "saved");
                }
            });

        coordinator.Queue("first");
        await firstStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        coordinator.Queue("superseded");
        coordinator.Queue("failed");
        releaseFirst.SetResult();
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["first", "failed"], saved);
        Assert.Equal(["synthetic failure"], outcomes);
        _ = Assert.IsType<IOException>(coordinator.LastFailure);

        coordinator.Queue("latest");
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["first", "failed", "latest"], saved);
        Assert.Equal(["synthetic failure", "saved"], outcomes);
    }

    /// <summary>
    /// Independent review finding F-1 (P1): the coordinator can already own a save as latest (queue order, not
    /// superseded while writing) and report its outcome, yet a caller that applies that outcome later — after an
    /// <c>await</c> back to a UI thread, for example — must re-check freshness at that later point, because a
    /// newer snapshot can be queued in between. The reported generation, checked again through
    /// <see cref="LatestSnapshotPersistenceCoordinator{TSnapshot}.IsCurrentGeneration"/> once that newer snapshot
    /// exists, must then read as stale even though the coordinator itself already reported the outcome as terminal
    /// and latest.
    /// </summary>
    [Fact]
    public async Task GenerationStaysCurrentOnlyUntilANewerSnapshotIsQueued()
    {
        TaskCompletionSource bStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseB = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<(Exception? Failure, long Generation)> reported = [];
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            async (snapshot, _) =>
            {
                if (snapshot == "B")
                {
                    bStarted.SetResult();
                    await releaseB.Task;
                }
            },
            static snapshot => snapshot,
            (failure, generation) =>
            {
                lock (reported)
                {
                    reported.Add((failure, generation));
                }
            });

        coordinator.Queue("A");
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
        (Exception? aFailure, long aGeneration) = Assert.Single(reported);
        Assert.Null(aFailure);
        // Nothing newer is queued yet: applying A's outcome right now would still be correct.
        Assert.True(coordinator.IsCurrentGeneration(aGeneration));

        // B is queued only after A's own completion already reported — the gap a UI dispatcher post leaves open.
        coordinator.Queue("B");
        await bStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Applying A's outcome now must recognize it as stale, even though the coordinator already reported it as
        // a terminal, non-superseded save; only B's own future report may still clear a notice for this state.
        Assert.False(coordinator.IsCurrentGeneration(aGeneration));

        releaseB.SetResult();
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, reported.Count);
        (Exception? bFailure, long bGeneration) = reported[1];
        Assert.Null(bFailure);
        Assert.True(coordinator.IsCurrentGeneration(bGeneration));
    }

    /// <summary>Retry re-queues the latest captured snapshot through the same serialized coordinator.</summary>
    [Fact]
    public async Task CoordinatorRetryRequeuesLatestCapturedSnapshot()
    {
        int captures = 0;
        List<string> saved = [];
        List<Exception?> outcomes = [];
        bool fail = true;
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            (snapshot, _) =>
            {
                saved.Add(snapshot);
                return fail ? Task.FromException(new IOException("synthetic failure")) : Task.CompletedTask;
            },
            snapshot =>
            {
                captures++;
                return snapshot + "#captured";
            },
            (failure, _) => outcomes.Add(failure));

        Assert.False(coordinator.TryRetry());
        coordinator.Queue("latest");
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(coordinator.TryRetry());
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
        fail = false;
        Assert.True(coordinator.TryRetry());
        await coordinator.CompleteAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["latest#captured", "latest#captured", "latest#captured"], saved);
        Assert.Equal(1, captures);
        Assert.Equal(3, outcomes.Count);
        _ = Assert.IsType<IOException>(outcomes[0]);
        _ = Assert.IsType<IOException>(outcomes[1]);
        Assert.Null(outcomes[2]);
        Assert.False(coordinator.TryRetry());
    }

    /// <summary>A failing outcome observer cannot stop later saves from running and being observed.</summary>
    [Fact]
    public async Task CoordinatorObserverFailureDoesNotPoisonLaterSaves()
    {
        List<string> saved = [];
        int observed = 0;
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            (snapshot, _) =>
            {
                saved.Add(snapshot);
                return Task.CompletedTask;
            },
            static snapshot => snapshot,
            (_, _) =>
            {
                observed++;
                throw new InvalidOperationException("synthetic observer failure");
            });

        coordinator.Queue("first");
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);
        coordinator.Queue("second");
        await coordinator.WaitForIdleAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second"], saved);
        Assert.Equal(2, observed);
        Assert.Null(coordinator.LastFailure);
    }

    /// <summary>A preference save failure reaches its coordinator instead of being swallowed by the store.</summary>
    [Fact]
    public async Task PreferenceSaveFailureReachesCaller()
    {
        var files = new ScriptedStateFiles(new UnreachableFiles(), IsolatedLocalState.CreateDirectory("f08-unreachable"));
        files.Fail(files.PreferencesPath, static () => new UnauthorizedAccessException("synthetic access denied"));

        UnauthorizedAccessException failure = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            ShellPreferenceFileStore.SaveAsync(
                files,
                files.PreferencesPath,
                ShellPreferenceSnapshot.Default,
                TestContext.Current.CancellationToken));

        Assert.Equal("synthetic access denied", failure.Message);
    }

    /// <summary>The reason follows the failure category; unknown failures stay generic.</summary>
    [Theory]
    [InlineData("access", "LocalStateSaveAccessDeniedReason")]
    [InlineData("disk-full", "LocalStateSaveStorageFullReason")]
    [InlineData("handle-disk-full", "LocalStateSaveStorageFullReason")]
    [InlineData("sharing", "LocalStateSaveFileInUseReason")]
    [InlineData("lock", "LocalStateSaveFileInUseReason")]
    [InlineData("too-large", "LocalStateSaveTooLargeReason")]
    [InlineData("io", "LocalStateSaveUnexpectedReason")]
    [InlineData("other", "LocalStateSaveUnexpectedReason")]
    public void NoticeReasonFollowsFailureCategory(string category, string resourceKey)
    {
        Exception failure = category switch
        {
            "access" => new UnauthorizedAccessException("denied"),
            "disk-full" => new IOException("full", unchecked((int)0x80070070)),
            "handle-disk-full" => new IOException("full", unchecked((int)0x80070027)),
            "sharing" => new IOException("in use", unchecked((int)0x80070020)),
            "lock" => new IOException("locked", unchecked((int)0x80070021)),
            "too-large" => new ReportHistoryPersistenceException(
                ReportHistoryPersistenceFailure.EntryTooLargeToPersist, "too large"),
            "io" => new IOException("generic"),
            _ => new InvalidOperationException("other"),
        };
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            ShellTextResources text = ShellTextResources.For(language);
            var notice = new LocalStateSaveNoticeViewModel(() => text, DebugMessageCenter());
            notice.ObserveSave(LocalStateSaveTarget.ReportHistory, failure);
            string expected = text.Format(resourceKey, text.LocalStateReportHistoryLabel);
            Assert.Equal(expected, notice.AccessibleStatus);
            Assert.Equal(expected.Split('\n', 2)[0], notice.Title);
            Assert.Equal(expected.Split('\n', 2)[1], notice.Detail);
            string[] lines = notice.AccessibleStatus.Split('\n');
            Assert.Equal(3, lines.Length);
            if (resourceKey == "LocalStateSaveUnexpectedReason")
            {
                Assert.Equal(language == ShellLanguage.English ? "Select Retry." : "請選取「重試」。", lines[2]);
            }
            Assert.Equal(3, lines.Distinct(StringComparer.Ordinal).Count());
            Assert.EndsWith(language == ShellLanguage.English ? "." : "。", lines[0], StringComparison.Ordinal);
            Assert.Equal(expected + Environment.NewLine + failure.Message, notice.DetailToolTip);
            notice.Detach();
        }
    }

    /// <summary>A redirected local-state directory has an actionable reason and cannot be retried in this process.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RedirectedLocalStateShowsDiagnosticAndDisablesRetry(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese
            ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var notice = new LocalStateSaveNoticeViewModel(() => text, DebugMessageCenter());
        int retries = 0;
        notice.Attach(LocalStateSaveTarget.Preferences, () => { retries++; return true; });
        var failure = new IOException("Could not anchor local file directory (NTSTATUS 0xC000050B).",
            unchecked((int)0x8007112B));

        notice.ObserveSave(LocalStateSaveTarget.Preferences, failure);

        Assert.Contains(chinese ? "作業系統重新導向了本機狀態資料夾" :
            "Windows redirected NFC's local state folder", notice.Detail, StringComparison.Ordinal);
        Assert.Contains(chinese ? "請直接啟動本程式" : "Launch NFC directly", notice.Detail,
            StringComparison.Ordinal);
        Assert.DoesNotContain("NTSTATUS 0xC000050B", notice.Detail, StringComparison.Ordinal);
        Assert.Contains("NTSTATUS 0xC000050B", notice.DetailToolTip, StringComparison.Ordinal);
        Assert.Equal(text.LocalStateSaveRedirectedReason, notice.AccessibleStatus);
        Assert.False(notice.IsRetryAvailable);
        Assert.False(notice.RetryCommand.CanExecute(null));
        notice.RetryCommand.Execute(null);
        Assert.Equal(0, retries);
    }

    /// <summary>A permanent failure does not prevent Retry for another recoverable target.</summary>
    [Fact]
    public void RetrySkipsRedirectedTargetButRequeuesRecoverableTarget()
    {
        var notice = new LocalStateSaveNoticeViewModel(() => ShellTextResources.For(ShellLanguage.English), DebugMessageCenter());
        List<LocalStateSaveTarget> retries = [];
        notice.Attach(LocalStateSaveTarget.Preferences, () => { retries.Add(LocalStateSaveTarget.Preferences); return true; });
        notice.Attach(LocalStateSaveTarget.ReportHistory,
            () => { retries.Add(LocalStateSaveTarget.ReportHistory); return true; });
        notice.ObserveSave(LocalStateSaveTarget.Preferences,
            new IOException("NTSTATUS 0xC000050B", unchecked((int)0x8007112B)));
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new IOException("sharing violation",
            unchecked((int)0x80070020)));

        Assert.True(notice.RetryCommand.CanExecute(null));
        notice.RetryCommand.Execute(null);
        Assert.Equal([LocalStateSaveTarget.ReportHistory], retries);
    }

    /// <summary>The redirected failure keeps diagnostics in the tooltip while the Retry control is absent.</summary>
    [AvaloniaFact]
    public async Task RedirectedNoticeKeepsDiagnosticInTooltipAndHidesRetry()
    {
        using var workspace = TempWorkspace.Create("local-state-redirect-notice");
        (PresentationHostServices services, ScriptedStateFiles files) = await CreateScriptedServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default)
        { Width = 1280, Height = 860 };
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            files.Fail(files.PreferencesPath, static () => new IOException(
                "Could not anchor local file directory (NTSTATUS 0xC000050B).",
                unchecked((int)0x8007112B)));
            var shell = (MainWindowViewModel)window.DataContext!;
            shell.ExpandInputDetailsByDefault = !shell.ExpandInputDetailsByDefault;
            LocalStateSaveNoticeViewModel notice = Notice(window);
            ((MainWindowViewModel)window.DataContext!).MessageCenter.ToggleDebugActivityCommand.Execute(null);
            await WaitUntilAsync(() => notice.IsVisible);
            window.UpdateLayout();

            Border host = window.FindControl<Border>(NoticeHostName)!;
            TextBlock detail = Assert.Single(host.GetVisualDescendants().OfType<TextBlock>(),
                block => block.Text == notice.Detail);
            Assert.True(detail.IsEffectivelyVisible);
            Assert.DoesNotContain("NTSTATUS 0xC000050B", detail.Text, StringComparison.Ordinal);
            Assert.Contains("NTSTATUS 0xC000050B", notice.DetailToolTip, StringComparison.Ordinal);
            Assert.True(detail.TextLayout.Height <= detail.Bounds.Height + 1);
            Assert.Equal(notice.AccessibleStatus, AutomationProperties.GetName(host));
            Assert.False(window.FindControl<Button>(RetryButtonName)!.IsVisible);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>A language change republishes the notice text; success of an unfailed state changes nothing.</summary>
    [Fact]
    public void NoticeRelocalizesAndIgnoresUnrelatedSuccess()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        var notice = new LocalStateSaveNoticeViewModel(() => text, DebugMessageCenter());
        List<string?> changed = [];
        notice.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        notice.ObserveSave(LocalStateSaveTarget.Preferences, null);
        Assert.Empty(changed);
        notice.ObserveSave(LocalStateSaveTarget.Preferences, new UnauthorizedAccessException("denied"));
        changed.Clear();
        text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        notice.ApplyLanguageChanged();

        Assert.Contains(nameof(LocalStateSaveNoticeViewModel.Detail), changed);
        Assert.Contains(nameof(LocalStateSaveNoticeViewModel.RetryLabel), changed);
        Assert.Equal("重試", notice.RetryLabel);
        Assert.Equal("寫入遭拒。", notice.Title);
        Assert.Equal(Detail(text.LocalStateSaveAccessDeniedReason, text.LocalStatePreferencesLabel),
            notice.Detail);
        Assert.Equal(notice.AccessibleStatus + Environment.NewLine + "denied", notice.DetailToolTip);
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, null);
        Assert.True(notice.IsVisible);
    }

    /// <summary>Retry reaches every failed state's owner once; a detached notice ignores outcomes and Retry.</summary>
    [Fact]
    public void RetryReachesFailedOwnersUntilDetached()
    {
        var notice = new LocalStateSaveNoticeViewModel(() => ShellTextResources.For(ShellLanguage.English), DebugMessageCenter());
        List<LocalStateSaveTarget> retried = [];
        notice.Attach(LocalStateSaveTarget.ReportHistory, () =>
        {
            retried.Add(LocalStateSaveTarget.ReportHistory);
            return true;
        });
        notice.Attach(LocalStateSaveTarget.Preferences, () =>
        {
            retried.Add(LocalStateSaveTarget.Preferences);
            return true;
        });
        Assert.False(notice.RetryCommand.CanExecute(null));

        notice.ObserveSave(LocalStateSaveTarget.Preferences, new IOException("failed"));
        notice.RetryCommand.Execute(null);
        Assert.Equal([LocalStateSaveTarget.Preferences], retried);
        Assert.True(notice.IsVisible);

        notice.Detach();
        Assert.False(notice.RetryCommand.CanExecute(null));
        notice.RetryCommand.Execute(null);
        notice.ObserveSave(LocalStateSaveTarget.Preferences, null);
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new IOException("late"));
        Assert.Equal([LocalStateSaveTarget.Preferences], retried);
        Assert.Equal(notice.AccessibleStatus + Environment.NewLine + "failed", notice.DetailToolTip);
    }

    /// <summary>Clearing the latest failure keeps the target paired with the remaining failure.</summary>
    [Fact]
    public void ClearingLatestFailureKeepsRemainingTargetInFacts()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        var notice = new LocalStateSaveNoticeViewModel(() => text);
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new UnauthorizedAccessException("raw denial"));
        notice.ObserveSave(LocalStateSaveTarget.Preferences, new IOException("raw failure"));
        notice.ObserveSave(LocalStateSaveTarget.Preferences, null);
        Assert.Equal(text.Format("LocalStateSaveAccessDeniedReason", text.LocalStateReportHistoryLabel), notice.AccessibleStatus);
    }

    /// <summary>Read failure copy retains the known file and the correct fallback in both languages.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadFailureCopyNamesTheFileAndFallback(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese
            ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        foreach (LocalStateSaveTarget target in Enum.GetValues<LocalStateSaveTarget>())
        {
            string fileName = target == LocalStateSaveTarget.Preferences ? "preferences.v1.json" : "report-history.v1.json";
            string path = Path.Combine("C:/Users/Example/AppData/Local/NvtFwCombiner", fileName);
            string key = target == LocalStateSaveTarget.Preferences
                ? "LocalStatePreferencesReadFailed" : "LocalStateReportHistoryReadFailed";
            string message = text.GetLocalStateReadFailure(target, fileName);
            Assert.Equal(text.Format(key, fileName), message);
            Assert.Equal(3, message.Split('\n').Length);
            Assert.EndsWith(chinese ? "。" : ".", message.Split('\n')[0], StringComparison.Ordinal);
            Assert.Contains(fileName, message, StringComparison.Ordinal);
            MessageCenterViewModel center = DebugMessageCenter();
            center.ToggleDebugActivityCommand.Execute(null);
            var notice = new LocalStateSaveNoticeViewModel(() => text, center);
            int retries = 0;
            notice.Attach(target, () => { retries++; return true; });
            notice.ObserveRead(target, path, "raw read failure");
            Assert.Equal(message, notice.AccessibleStatus);
            Assert.DoesNotContain(path, notice.AccessibleStatus, StringComparison.Ordinal);
            Assert.Equal(message, notice.DetailToolTip);
            center.ToggleDebugActivityCommand.Execute(null);
            Assert.Equal(message + Environment.NewLine + path + Environment.NewLine + "raw read failure", notice.DetailToolTip);
            Assert.DoesNotContain("raw read failure", notice.AccessibleStatus, StringComparison.Ordinal);
            Assert.Equal(message.Split('\n', 2)[0], notice.Title);
            Assert.Equal(message.Split('\n', 2)[1], notice.Detail);
            Assert.False(notice.IsRetryAvailable);
            notice.RetryCommand.Execute(null);
            Assert.Equal(0, retries);
            text = ShellTextResources.For(chinese ? ShellLanguage.English : ShellLanguage.ChineseTraditional);
            notice.ApplyLanguageChanged();
            Assert.Equal(text.GetLocalStateReadFailure(target, fileName), notice.AccessibleStatus);
            Assert.Equal(notice.AccessibleStatus + Environment.NewLine + path + Environment.NewLine + "raw read failure", notice.DetailToolTip);
            Assert.False(notice.RetryCommand.CanExecute(null));
            notice.ObserveSave(target, null);
            Assert.False(notice.IsVisible);
            Assert.Empty(notice.DetailToolTip);
            text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        }
    }

    /// <summary>The displayed read notice offers no save retry; other targets retain their save failures.</summary>
    [Fact]
    public void ReadNoticeNeverRetriesAnotherTargetsSaveAndSuccessfulReadPreservesSaveFailure()
    {
        var notice = new LocalStateSaveNoticeViewModel(() => ShellTextResources.For(ShellLanguage.English));
        int retries = 0;
        notice.Attach(LocalStateSaveTarget.ReportHistory, () => { retries++; return true; });
        notice.ObserveSave(LocalStateSaveTarget.ReportHistory, new IOException("write failed"));
        notice.ObserveRead(LocalStateSaveTarget.ReportHistory, "history.json", null);
        Assert.True(notice.IsRetryAvailable);
        notice.ObserveRead(LocalStateSaveTarget.Preferences, "preferences.json", "raw read failure");
        Assert.False(notice.IsRetryAvailable);
        notice.RetryCommand.Execute(null);
        Assert.Equal(0, retries);
        notice.ObserveSave(LocalStateSaveTarget.Preferences, null);
        Assert.True(notice.IsRetryAvailable);
        notice.RetryCommand.Execute(null);
        Assert.Equal(1, retries);
        notice.Detach();
        notice.ObserveRead(LocalStateSaveTarget.Preferences, "late.json", "late read failure");
        Assert.DoesNotContain("late.json", notice.DetailToolTip, StringComparison.Ordinal);
    }

    /// <summary>The approved reference state: the NT51923 standard Merge page with both inputs loaded.</summary>
    private static UiLaunchOptions ReferenceMergeLaunch()
    {
        return UiLaunchOptions.Parse(["--workflow", "standard-merge", "--ic", "NT51923", "--ic-num", "single",
            "--dp", RepositoryPaths.FromTestData(ReferenceCase + "nt51923-dp-input.bin"),
            "--tp", RepositoryPaths.FromTestData(ReferenceCase + "nt51923-tp-input.bin")]);
    }

    /// <summary>
    /// Owner decision 42: the open Retry tooltip sits beside the button on its left, centred on it inside the
    /// strip, and covers neither the button, the status text nor the composition rail.
    /// </summary>
    private static ToolTip AssertRetryTooltipBesideButton(Window window, Button retry, Border host)
    {
        ToolTip tip = Assert.Single(window.GetVisualDescendants().OfType<ToolTip>());
        Rect tipBounds = Bounds(tip, window);
        Rect button = Bounds(retry, window);
        Rect strip = Bounds(host, window);
        Assert.InRange(button.Left - tipBounds.Right, 0, 16);
        Assert.Equal(button.Center.Y, tipBounds.Center.Y, tolerance: 1);
        Assert.True(tipBounds.Top >= strip.Top && tipBounds.Bottom <= strip.Bottom,
            $"The Retry tooltip {tipBounds} leaves the strip {strip}.");
        TextBlock[] texts = [.. host.GetVisualDescendants().OfType<TextBlock>()
            .Where(block => block.IsEffectivelyVisible && block.FindAncestorOfType<Button>() is null)];
        Assert.Equal(3, texts.Length);
        foreach (TextBlock text in texts)
        {
            Rect ink = TextExtent(text, window);
            Assert.False(tipBounds.Intersects(ink), $"The Retry tooltip {tipBounds} covers '{text.Text}' at {ink}.");
        }

        Control[] outputActions = [.. window.GetVisualDescendants().OfType<Control>().Where(control =>
            control.IsEffectivelyVisible && control.Name == "CompositionBuildActionRail")];
        foreach (Control action in outputActions)
        {
            Rect actionBounds = Bounds(action, window);
            Assert.False(tipBounds.Intersects(actionBounds), $"The Retry tooltip {tipBounds} covers output actions {actionBounds}.");
        }

        return tip;
    }

    /// <summary>Saves the rendered window for owner review when NFC_VISUAL_OUTPUT_DIR is set.</summary>
    private static void SaveFrame(Window window, string fileName)
    {
        string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            return;
        }

        Render(window);
        _ = Directory.CreateDirectory(outputDirectory);
        using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        frame.SavePng(System.IO.Path.Combine(outputDirectory, fileName));
    }

    /// <summary>The laid-out text of a text block, not its stretched arrange slot.</summary>
    private static Rect TextExtent(TextBlock block, Visual window)
    {
        Point origin = block.TranslatePoint(default, window)!.Value;
        return new Rect(
            origin.X + block.Padding.Left,
            origin.Y + block.Padding.Top,
            block.TextLayout.WidthIncludingTrailingWhitespace,
            block.TextLayout.Height);
    }

    private static LocalStateSaveNoticeViewModel Notice(Window window)
    {
        return Assert.IsType<LocalStateSaveNoticeViewModel>(window.FindControl<Border>(NoticeHostName)!.DataContext);
    }

    /// <summary>
    /// The window's own preference-persistence coordinator, reached through reflection since it is a private
    /// field. Used only as a deterministic synchronization point (<c>WaitForIdleAsync</c>,
    /// <c>IsCurrentGeneration</c>): the field is internal-visible-to-tests <see cref="LatestSnapshotPersistenceCoordinator{TSnapshot}"/>
    /// state, not a production seam added for this test.
    /// </summary>
    private static LatestSnapshotPersistenceCoordinator<ShellPreferenceSnapshot> ShellPreferenceCoordinator(
        MainWindow window)
    {
        FieldInfo field = typeof(MainWindow).GetField("_shellPreferencePersistence",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        return (LatestSnapshotPersistenceCoordinator<ShellPreferenceSnapshot>)field.GetValue(window)!;
    }

    /// <summary>The window's own report-history coordinator, reached the same way and for the same use.</summary>
    private static LatestSnapshotPersistenceCoordinator<IReadOnlyList<ReportHistorySnapshot>> ReportHistoryCoordinator(
        MainWindow window)
    {
        FieldInfo field = typeof(MainWindow).GetField("_reportHistoryPersistence",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        return (LatestSnapshotPersistenceCoordinator<IReadOnlyList<ReportHistorySnapshot>>)field.GetValue(window)!;
    }

    private static MessageCenterViewModel DebugMessageCenter()
    {
        MessageCenterViewModel center = PresentationTestHost.CreateViewModel().MessageCenter;
        center.ToggleDebugActivityCommand.Execute(null);
        return center;
    }

    private static string Detail(string reason, string target)
    {
        return string.Format(CultureInfo.CurrentCulture, reason, target).Split('\n', 2)[1];
    }

    private static Rect Bounds(Visual control, Visual window)
    {
        Point origin = control.TranslatePoint(default, window)!.Value;
        return new Rect(origin, control.Bounds.Size);
    }

    /// <summary>
    /// The approved reference's refresh glyph fills the 16 px icon: a ring open on its right side between the free
    /// end at the lower right and a right-angle arrowhead whose corner sits on the ring at the upper right.
    /// </summary>
    private static void AssertApprovedRefreshGlyph(ShapePath refresh)
    {
        Geometry glyph = Assert.IsType<Geometry>(refresh.Data, exactMatch: false);
        var pen = new Pen(Brushes.Black, refresh.StrokeThickness, lineCap: refresh.StrokeLineCap,
            lineJoin: refresh.StrokeJoin);
        Rect extent = glyph.GetRenderBounds(pen);
        Assert.Equal(new Size(16, 16), new Size(refresh.Width, refresh.Height));
        Assert.InRange(extent.Width, 14, 16.5);
        Assert.InRange(extent.Height, 14, 16.5);
        Assert.True(extent.Left >= -0.25 && extent.Top >= -0.25 && extent.Right <= 16.25 && extent.Bottom <= 16.25,
            $"The refresh glyph {extent} leaves its 16 px icon.");
        (Point Anchor, bool IsInked, string Part)[] anatomy =
        [
            (new Point(1.5, 8), true, "ring at 9 o'clock"),
            (new Point(8, 1.5), true, "ring at 12 o'clock"),
            (new Point(8, 14.5), true, "ring at 6 o'clock"),
            (new Point(14.3, 6.3), true, "arrowhead corner on the ring at the upper right"),
            (new Point(14.3, 2), true, "arrowhead arm rising from the corner"),
            (new Point(10, 6.3), true, "arrowhead arm running left from the corner"),
            (new Point(14.6, 8.6), false, "ring opening at 3 o'clock"),
            (new Point(8, 8), false, "hollow centre"),
        ];
        foreach ((Point anchor, bool isInked, string part) in anatomy)
        {
            Assert.True(glyph.StrokeContains(pen, anchor) == isInked, $"Refresh glyph {part} at {anchor}.");
        }
    }

    /// <summary>The WCAG 2 contrast ratio between two solid brushes meets the minimum.</summary>
    private static void AssertContrast(IBrush? foreground, IBrush? background, double minimum)
    {
        Color text = Assert.IsType<ISolidColorBrush>(foreground, exactMatch: false).Color;
        Color surface = Assert.IsType<ISolidColorBrush>(background, exactMatch: false).Color;
        double lighter = Math.Max(Luminance(text), Luminance(surface));
        double darker = Math.Min(Luminance(text), Luminance(surface));
        double ratio = (lighter + 0.05) / (darker + 0.05);
        Assert.True(ratio >= minimum, $"{text} on {surface} has contrast {ratio:F2}:1; expected at least {minimum:F1}:1.");

        static double Luminance(Color color)
        {
            return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
        }

        static double Linear(byte component)
        {
            double value = component / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }

    private static void AssertBrush(Control control, IBrush? actual, string resourceKey)
    {
        Assert.True(control.TryFindResource(resourceKey, control.ActualThemeVariant, out object? expected),
            $"Missing resource '{resourceKey}'.");
        Assert.Equal(
            Assert.IsType<ISolidColorBrush>(expected, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(actual, exactMatch: false).Color);
    }

    /// <summary>Counts rendered pixels in a control's inset area that clearly differ from the area's corner.</summary>
    private static int CountInkPixels(Window window, Control control, double inset)
    {
        Render(window);
        using Avalonia.Media.Imaging.Bitmap frame = Assert.IsType<Avalonia.Media.Imaging.Bitmap>(
            window.GetLastRenderedFrame(), exactMatch: false);
        double scale = frame.PixelSize.Width / window.Bounds.Width;
        Rect bounds = Bounds(control, window);
        var region = new PixelRect(
            (int)Math.Ceiling((bounds.X + inset) * scale),
            (int)Math.Ceiling((bounds.Y + inset) * scale),
            (int)Math.Floor((bounds.Width - (2 * inset)) * scale),
            (int)Math.Floor((bounds.Height - (2 * inset)) * scale));
        int stride = region.Width * 4;
        byte[] pixels = new byte[stride * region.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(region, handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        // The corner pixel is the background; ink is any pixel whose channels differ from it by a clear margin.
        (byte b, byte g, byte r) = (pixels[0], pixels[1], pixels[2]);
        int ink = 0;
        for (int offset = 0; offset < pixels.Length; offset += 4)
        {
            int difference = Math.Abs(pixels[offset] - b) + Math.Abs(pixels[offset + 1] - g) +
                Math.Abs(pixels[offset + 2] - r);
            if (difference > 96)
            {
                ink++;
            }
        }

        return ink;
    }

    private static void Render(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        wait.CancelAfter(timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return;
            }

            await Task.Delay(10, wait.Token);
        }
    }

    private static async Task<(PresentationHostServices Services, ScriptedStateFiles Files)> CreateScriptedServicesAsync(
        TempWorkspace workspace)
    {
        PresentationHostServices services = await CreateServicesAsync(workspace);
        var files = new ScriptedStateFiles(services.LocalFiles, services.LocalStateDirectory);
        return (new PresentationHostServices(services.Composition, services.FileReveal, services.SupportMatrix,
            services.SystemInformation, services.SystemDiagnosticsExporter, services.RawBinaryEditorFileSessions,
            services.CanonicalCatalogLoader, services.ExternalEnvironmentLoader, files, services.LocalStateDirectory),
            files);
    }

    /// <summary>
    /// One held write: the test observes its start and decides when it continues; a write that ignores
    /// cancellation still completes after its save was superseded.
    /// </summary>
    private sealed class WriteHold(string path, bool ignoresCancellation)
    {
        internal string Path { get; } = path;

        internal bool IgnoresCancellation { get; } = ignoresCancellation;

        internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Scripted write failures and holds over the host's isolated local-state store.</summary>
    private sealed class ScriptedStateFiles(ILocalFileStore inner, string localStateDirectory) : ILocalFileStore
    {
        internal string PreferencesPath { get; } = ShellPreferenceFileStore.PathIn(localStateDirectory);

        internal string HistoryPath { get; } = ReportHistoryFileStore.PathIn(localStateDirectory);

        private readonly Lock _gate = new();
        private readonly Dictionary<string, Func<Exception>?> _failures = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _completed = new(StringComparer.Ordinal);
        private WriteHold? _hold;
        private readonly Dictionary<string, string> _readErrors = new(StringComparer.Ordinal);

        internal string ReadError(string path)
        {
            lock (_gate) { return _readErrors[path]; }
        }

        internal void Fail(string path, Func<Exception>? failure)
        {
            lock (_gate)
            {
                _failures[path] = failure;
            }
        }

        internal int Completed(string path)
        {
            lock (_gate)
            {
                return _completed.GetValueOrDefault(path);
            }
        }

        internal WriteHold HoldNextWrite(string path, bool ignoresCancellation = false)
        {
            var hold = new WriteHold(path, ignoresCancellation);
            lock (_gate)
            {
                _hold = hold;
            }

            return hold;
        }

        public async ValueTask<T> ReadAsync<T>(string path, long maximumBytes,
            Func<Stream, CancellationToken, ValueTask<T>> project, CancellationToken cancellationToken)
        {
            try
            {
                return await inner.ReadAsync(path, maximumBytes, project, cancellationToken);
            }
            catch (Exception exception)
            {
                lock (_gate) { _readErrors[path] = exception.Message; }
                throw;
            }
        }

        public ValueTask<string> ReadTextAsync(string path, long maximumBytes, CancellationToken cancellationToken,
            Action<LocalFileReadProgress>? progress = null)
        {
            return inner.ReadTextAsync(path, maximumBytes, cancellationToken, progress);
        }

        public ValueTask<string> ReadTextAsync(Func<CancellationToken, ValueTask<Stream>> openReadAsync,
            long maximumBytes, CancellationToken cancellationToken)
        {
            return inner.ReadTextAsync(openReadAsync, maximumBytes, cancellationToken);
        }

        public async ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            WriteHold? hold;
            Func<Exception>? failure;
            lock (_gate)
            {
                hold = _hold?.Path == path ? _hold : null;
                if (hold is not null)
                {
                    _hold = null;
                }

                failure = _failures.GetValueOrDefault(path);
            }

            try
            {
                // The failure is fixed when the write starts, even if the test rearms it while the write is held.
                if (hold is not null)
                {
                    hold.Started.SetResult();
                    await hold.Released.Task.ConfigureAwait(false);
                }

                if (failure is not null)
                {
                    throw failure();
                }

                await inner.WriteAsync(path, bytes, hold?.IgnoresCancellation == true
                    ? CancellationToken.None
                    : cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                lock (_gate)
                {
                    _completed[path] = _completed.GetValueOrDefault(path) + 1;
                }
            }
        }

        public ValueTask<LocalFileDestinationInfo> InspectDestinationAsync(string path, CancellationToken cancellationToken)
        {
            return inner.InspectDestinationAsync(path, cancellationToken);
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes,
            LocalFileWriteOptions options, CancellationToken cancellationToken)
        {
            return options.RequireExistingParent ? inner.WriteAsync(path, bytes, options, cancellationToken)
                : WriteAsync(path, bytes, options.Mode, cancellationToken);
        }

        public ValueTask<bool> RefersToSameFileAsync(string first, string second, CancellationToken cancellationToken)
        {
            return inner.RefersToSameFileAsync(first, second, cancellationToken);
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes,
            LocalFileWriteMode mode, CancellationToken cancellationToken)
        {
            return mode == LocalFileWriteMode.ReplaceExisting ? WriteAsync(path, bytes, cancellationToken)
                : inner.WriteAsync(path, bytes, mode, cancellationToken);
        }
    }

    private sealed class UnreachableFiles : ILocalFileStore
    {
        public ValueTask<T> ReadAsync<T>(string path, long maximumBytes,
            Func<Stream, CancellationToken, ValueTask<T>> project, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected read.");
        }

        public ValueTask<string> ReadTextAsync(string path, long maximumBytes, CancellationToken cancellationToken,
            Action<LocalFileReadProgress>? progress = null)
        {
            throw new InvalidOperationException("Unexpected read.");
        }

        public ValueTask<string> ReadTextAsync(Func<CancellationToken, ValueTask<Stream>> openReadAsync,
            long maximumBytes, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected read.");
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected write.");
        }

        public ValueTask<LocalFileDestinationInfo> InspectDestinationAsync(string path, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected file access.");
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes,
            LocalFileWriteOptions options, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected file access.");
        }

        public ValueTask<bool> RefersToSameFileAsync(string first, string second, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected file access.");
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes,
            LocalFileWriteMode mode, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unexpected file access.");
        }
    }
}
