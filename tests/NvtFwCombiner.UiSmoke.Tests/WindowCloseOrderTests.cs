using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Order of the local-state flush and late failures around the close deadline.</summary>
/// <remarks>Runs alone because one test observes the process-wide unobserved task event.</remarks>
[Collection(UiProcessWideObservationCollection.Name)]
public sealed class WindowCloseOrderTests
{
    /// <summary>Report history and preference writes finish, or their deadline expires, before the final Closing event.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task LocalStateIsWrittenOrTimedOutBeforeFinalClose(bool expire, bool preferencesFirst)
    {
        var persistence = new HeldLocalStateWrites();
        (PresentationHostServices original, _) = await PresentationTestHost.CreateServicesAsync(persistence.Files);
        var held = new TaskCompletionSource<IEventBufferFormatConfigurationSession>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new PresentationHostServices(
            original.Composition, original.FileReveal, original.SupportMatrix,
            original.SystemInformation, original.SystemDiagnosticsExporter,
            original.RawBinaryEditorFileSessions, original.CanonicalCatalogLoader,
            original.ExternalEnvironmentLoader, original.LocalFiles, original.LocalStateDirectory,
            versionManagement: null, managedApplicationStartup: null, stableLauncherHandoff: null,
            eventBufferFormatConfigurationSessionFactory: _ => held.Task);
        using var window = new MainWindow(
            UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.SelectedTheme = "Dark";
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "close-order"), "close-order.json");
        await Task.WhenAll(persistence.HistoryStarted.Task, persistence.PreferencesStarted.Task)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        // A held settings load keeps the window draining until the test releases it.
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        var deadline = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sealing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource closed = ObserveLocalStateClose(window, persistence, deadline, sealing);
        try
        {
            CloseAndConfirm(window, shell);
            Assert.Equal(WindowClosePhase.Draining, window.ClosePhase);
            Assert.False(sealing.Task.IsCompleted);
            // State still accepts changes while the window drains, and the newer snapshots must be written too.
            shell.SelectedTheme = "Light";
            shell.Reports.LoadReportJson(
                ReportJsonSamples.Succeeded(runId: "close-order-late"), "close-order-late.json");
            window.Dispatcher.RunJobs();
            held.SetException(new InvalidOperationException("Controlled drain completion."));
            await sealing.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(WindowClosePhase.Sealing, window.ClosePhase);
            Assert.False(window.CloseAttempt.IsCompleted);
            if (expire)
            {
                persistence.Order.Enqueue("deadline");
                deadline.SetResult();
            }
            else
            {
                // Releasing off the UI thread runs that store's whole write chain before the probe below.
                await Task.Run(
                        () => (preferencesFirst ? persistence.ReleasePreferences : persistence.ReleaseHistory)
                            .SetResult(),
                        TestContext.Current.CancellationToken)
                    .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                await (preferencesFirst ? persistence.PreferencesFinished : persistence.HistoryFinished).Task
                    .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                window.Dispatcher.RunJobs();
                // One finished store is not enough.
                Assert.Equal(WindowClosePhase.Sealing, window.ClosePhase);
                Assert.False(window.CloseAttempt.IsCompleted);
                (preferencesFirst ? persistence.ReleaseHistory : persistence.ReleasePreferences).SetResult();
            }

            await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            string[] expected = expire ? ["sealing", "deadline", "closing"] : preferencesFirst
                ? ["sealing", "preferences", "history", "closing"]
                : ["sealing", "history", "preferences", "closing"];
            Assert.Equal(expected, persistence.Order.ToArray());
            if (!expire)
            {
                Assert.Equal(2, persistence.PreferenceWrites);
                Assert.Contains("\"Light\"", persistence.LastPreferences, StringComparison.Ordinal);
                Assert.Contains("close-order-late.json", persistence.LastHistory, StringComparison.Ordinal);
            }
        }
        finally
        {
            _ = held.TrySetCanceled(TestContext.Current.CancellationToken);
            _ = persistence.ReleaseHistory.TrySetResult();
            _ = persistence.ReleasePreferences.TrySetResult();
            _ = deadline.TrySetResult();
            await Task.WhenAll(persistence.HistoryFinished.Task, persistence.PreferencesFinished.Task)
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>A deadline releases close; work that fails later publishes nothing, starts no run and stays observed.</summary>
    [AvaloniaFact]
    public async Task FailureAfterCloseDeadlineStaysSilentAndObserved()
    {
        const string fault = "Controlled late failure.";
        var unobserved = new ConcurrentQueue<Exception>();
        void Capture(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            foreach (Exception exception in args.Exception.Flatten().InnerExceptions)
            {
                if (exception.Message == fault)
                {
                    unobserved.Enqueue(exception);
                    args.SetObserved();
                }
            }
        }

        TaskScheduler.UnobservedTaskException += Capture;
        using var stopCollect = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task collecting = Task.CompletedTask;
        try
        {
            WeakReference[] retired = await CloseBeforeLateFailureAsync(fault);
            collecting = CollectRetiredTasksAsync(retired, stopCollect.Token);
            await collecting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Empty(unobserved);
        }
        finally
        {
            await stopCollect.CancelAsync();
            try
            {
                await collecting;
            }
            catch (OperationCanceledException) when (stopCollect.IsCancellationRequested)
            {
            }

            TaskScheduler.UnobservedTaskException -= Capture;
        }
    }

    private static async Task<WeakReference[]> CloseBeforeLateFailureAsync(string fault)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Inline on the UI thread when released so the admitted discovery task faults before the GC probe.
        var discovery = new TaskCompletionSource<VersionManagementSnapshot>();
        IVersionManagementExperience experience =
            DispatchProxy.Create<IVersionManagementExperience, RunReportsListTests.ReportStorageProxy>();
        ((RunReportsListTests.ReportStorageProxy)experience).Call = (name, _) =>
        {
            Assert.Equal(nameof(IVersionManagementExperience.CheckAsync), name);
            entered.SetResult();
            return new ValueTask<VersionManagementSnapshot>(discovery.Task);
        };
        PresentationHostServices original = PresentationTestHost.CreateServices("0.10.5");
        var services = new PresentationHostServices(
            original.Composition, original.FileReveal, original.SupportMatrix,
            original.SystemInformation, original.SystemDiagnosticsExporter,
            original.RawBinaryEditorFileSessions, original.CanonicalCatalogLoader,
            original.ExternalEnvironmentLoader, original.LocalFiles, original.LocalStateDirectory,
            experience, managedApplicationStartup: null, stableLauncherHandoff: null);
        using var window = new MainWindow(
            UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        window.Show();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "late-fault"), "late-fault.json");
        string toast = shell.Reports.ReportToastText;
        var selection = new TaskCompletionSource<IStorageFile?>(TaskCreationOptions.RunContinuationsAsynchronously);
        IStorageProvider picker = DispatchProxy.Create<IStorageProvider, RunReportsListTests.ReportStorageProxy>();
        ((RunReportsListTests.ReportStorageProxy)picker).Call = (name, _) => name == "SaveFilePickerAsync"
            ? selection.Task : throw new NotSupportedException(name);
        var modal = new ReportModal { DataContext = shell.Reports };
        Task saving = modal.SaveReportAsync(picker);
        var deadline = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.CloseDeadlineFactory = _ => deadline.Task;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => _ = closed.TrySetResult();
        int notifications = 0;
        shell.Reports.PropertyChanged += (_, _) =>
        {
            if (closed.Task.IsCompleted)
            {
                notifications++;
            }
        };
        try
        {
            CloseAndConfirm(window, shell);
            Assert.Equal(WindowClosePhase.Draining, window.ClosePhase);
            Assert.False(saving.IsCompleted);
            deadline.SetResult();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(saving.IsCompleted);
            Assert.False(discovery.Task.IsCompleted);

            discovery.SetException(new InvalidOperationException(fault));
            Assert.True(discovery.Task.IsFaulted);
            selection.SetException(new InvalidOperationException(fault));
            await saving.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await shell.Reports.WhenSavesIdleAsync()
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            window.Dispatcher.RunJobs();
            Assert.Equal(toast, shell.Reports.ReportToastText);
            Assert.Equal(0, notifications);

            bool started = false;
            UiRunResultViewModel? lateRun = await shell.RunSession.RunCompositionAsync(
                shell.Merge.CaptureRunContext(ExperienceIds.StandardMerge, build: true), true,
                (_, _) =>
                {
                    started = true;
                    throw new InvalidOperationException("A late operation regained admission.");
                }, (_, _) => { });
            Assert.Null(lateRun);
            Assert.False(started);
            // Do not await or inspect the discovery fault: the window must observe it itself.
            return [new WeakReference(discovery.Task), new WeakReference(selection.Task), new WeakReference(saving)];
        }
        finally
        {
            _ = selection.TrySetResult(null);
            _ = discovery.TrySetCanceled(TestContext.Current.CancellationToken);
            _ = deadline.TrySetResult();
        }
    }

    /// <summary>A loaded report makes Close ask first, so the tests answer that question.</summary>
    private static void CloseAndConfirm(MainWindow window, MainWindowViewModel shell)
    {
        window.Close();
        if (shell.Navigation.IsExitConfirmationOpen)
        {
            shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
        }
    }

    private static async Task CollectRetiredTasksAsync(WeakReference[] retired, CancellationToken cancellationToken)
    {
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A pause lets dispatcher timers (the toast timer) release the retired window before the next probe.
            var paused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = DispatcherTimer.RunOnce(() => paused.TrySetResult(), TimeSpan.FromMilliseconds(50));
            await paused.Task.WaitAsync(cancellationToken);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        while (retired.Any(static task => task.IsAlive));
    }

    private static TaskCompletionSource ObserveLocalStateClose(
        MainWindow window,
        HeldLocalStateWrites persistence,
        TaskCompletionSource deadline,
        TaskCompletionSource sealing)
    {
        window.CloseDeadlineFactory = duration =>
        {
            Assert.Equal(TimeSpan.FromSeconds(5), duration);
            if (window.ClosePhase == WindowClosePhase.Sealing)
            {
                persistence.Order.Enqueue("sealing");
                _ = sealing.TrySetResult();
            }

            return deadline.Task;
        };
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closing += (_, _) =>
        {
            if (window.ClosePhase == WindowClosePhase.Closing)
            {
                persistence.Order.Enqueue("closing");
            }
        };
        window.Closed += (_, _) => _ = closed.TrySetResult();
        return closed;
    }

    private sealed class HeldLocalStateWrites
    {
        // Write callbacks can run off the UI thread, so counters and snapshots use Interlocked and Volatile.
        private int _historyWrites;
        private int _preferenceWrites;
        private string _lastHistory = "";
        private string _lastPreferences = "";

        internal HeldLocalStateWrites()
        {
            Files = DispatchProxy.Create<ILocalFileStore, RunReportsListTests.ReportStorageProxy>();
            ((RunReportsListTests.ReportStorageProxy)Files).Call = (name, args) => name switch
            {
                nameof(ILocalFileStore.ReadAsync) => throw new LocalFileNotFoundException("No saved state."),
                nameof(ILocalFileStore.WriteAsync) =>
                    new ValueTask(WriteAsync((string)args![0]!, (ReadOnlyMemory<byte>)args[1]!)),
                _ => throw new NotSupportedException(name),
            };
        }

        internal TaskCompletionSource HistoryStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource PreferencesStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        // Synchronous continuations on purpose: the releasing thread finishes the write chain before it returns.
        internal TaskCompletionSource ReleaseHistory { get; } = new();
        internal TaskCompletionSource ReleasePreferences { get; } = new();
        internal TaskCompletionSource HistoryFinished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource PreferencesFinished { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal ConcurrentQueue<string> Order { get; } = new();
        internal ILocalFileStore Files { get; }
        internal int PreferenceWrites => Volatile.Read(ref _preferenceWrites);
        internal string LastHistory => Volatile.Read(ref _lastHistory);
        internal string LastPreferences => Volatile.Read(ref _lastPreferences);

        private async Task WriteAsync(string path, ReadOnlyMemory<byte> bytes)
        {
            bool history = Path.GetFileName(path) == "report-history.v1.json";
            bool first = (history
                ? Interlocked.Increment(ref _historyWrites)
                : Interlocked.Increment(ref _preferenceWrites)) == 1;
            _ = (history ? HistoryStarted : PreferencesStarted).TrySetResult();
            await (history ? ReleaseHistory : ReleasePreferences).Task
                .WaitAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
            if (first)
            {
                Order.Enqueue(history ? "history" : "preferences");
            }

            string text = Encoding.UTF8.GetString(bytes.Span);
            if (history)
            {
                Volatile.Write(ref _lastHistory, text);
            }
            else
            {
                Volatile.Write(ref _lastPreferences, text);
            }

            _ = (history ? HistoryFinished : PreferencesFinished).TrySetResult();
        }
    }
}
