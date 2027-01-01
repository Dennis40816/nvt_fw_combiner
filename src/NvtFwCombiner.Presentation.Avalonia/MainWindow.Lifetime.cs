using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using Avalonia.Controls;
using Avalonia.Threading;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    private readonly WindowPublicationLease _windowPublication = new();
    private bool _finalClosePosted;
    private bool _internalFinalClose;
    private bool _deferredActivationRequested;
    private bool _isExitConfirmed;
    // The close has written local state, or given up; run results are no longer published.
    private bool _isCloseFlushDone;
    internal WindowClosePhase ClosePhase { get; private set; } = WindowClosePhase.Open;
    internal Task CloseAttempt { get; private set; } = Task.CompletedTask;
    private readonly List<Task> _sessionTasks = [];
    private bool _preloadReleaseScheduled;
    internal Task StartupWork { get; private set; } = Task.CompletedTask;
    internal Func<TimeSpan, Task> CloseDeadlineFactory { get; set; } = static duration => Task.Delay(duration);

    private void ConfirmExit()
    {
        _isExitConfirmed = true;
        Close();
    }

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (ClosePhase == WindowClosePhase.Closing)
        {
            if (!_internalFinalClose)
            {
                e.Cancel = true;
                return;
            }
            _internalFinalClose = false;
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        _isExitConfirmed |= LaunchCoordinator.CaptureSession.CancelForClose();
        if (ClosePhase != WindowClosePhase.Open || _isDisposed)
        {
            base.OnClosing(e);
            return;
        }

        if (_hasFailedStableLauncherHandoff)
        {
            // Unsaved Hex edits are the one thing this close still asks about (ADR 0082).
            if (!_isExitConfirmed && !_restartThroughStableLauncher &&
                DataContext is MainWindowViewModel { LoadedHexEditorWorkspace: { HasUnsavedChanges: true } hex } asking)
            {
                asking.Settings.CloseQuestionCount++;
                UiEvents.Run(this, async () => { if (await hex.CanDiscardChangesAsync()) { ConfirmExit(); } });
                base.OnClosing(e);
                return;
            }
            _isExitConfirmed = true;
            _closeAfterFailedHandoff = !_restartThroughStableLauncher;
        }

        if (!_isExitConfirmed && !_restartThroughStableLauncher && DataContext is MainWindowViewModel shell)
        {
            bool hasFiles = shell.HasSelectedFiles;
            bool hasSettingsDraft = shell.Settings.HasEventBufferFormatUnsavedChanges || shell.Settings.HasToolchainUnsavedChanges;
            if (hasFiles || hasSettingsDraft)
            {
                shell.Navigation.RequestExitConfirmation(ConfirmExit, hasFiles, hasSettingsDraft);
                base.OnClosing(e);
                return;
            }
        }

        _isExitConfirmed = true;
        ClosePhase = WindowClosePhase.Draining;
        IsEnabled = false;
        CloseAttempt = RunCloseAttemptAsync();
        ObserveCloseAttempt(CloseAttempt);
        base.OnClosing(e);
    }

    private async Task RunCloseAttemptAsync()
    {
        try
        {
            try
            {
                _startupLoadCancellation.Cancel();
                if (DataContext is MainWindowViewModel viewModel)
                {
                    viewModel.RunSession.CancelActiveRun();
                    _preloadSession.StopAcceptingAndRevoke();
                    using var stopDrain = new CancellationTokenSource();
                    try
                    {
                        var work = Task.WhenAll(_preloadSession.AllUsersSettled,
                            DrainAdmittedWindowWorkAsync(viewModel, stopDrain.Token));
                        await WaitWithinCloseDeadlineAsync(work);
                    }
                    finally
                    {
                        stopDrain.Cancel();
                    }
                }
                else
                {
                    _preloadSession.StopAcceptingAndRevoke();
                    await WaitWithinCloseDeadlineAsync(Task.WhenAll(
                        [_preloadSession.AllUsersSettled, .. _sessionTasks]));
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Window close work drain failed: {0}", exception);
            }
            finally
            {
                if (DataContext is MainWindowViewModel timedOutViewModel &&
                    !timedOutViewModel.RunSession.ActiveRunCompletion.IsCompleted)
                {
                    timedOutViewModel.RunSession.RevokeActiveRun();
                }
            }

            ClosePhase = WindowClosePhase.Sealing;
            _windowPublication.Suspend();
            _localStateSealed = true;
            try
            {
                var completion = Task.WhenAll(
                    _reportHistoryPersistence.CompleteAsync(),
                    _shellPreferencePersistence.CompleteAsync());
                await WaitWithinCloseDeadlineAsync(completion);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Window close local-state flush failed: {0}", exception);
            }
            finally
            {
                _isCloseFlushDone = true;
            }

            if (_restartThroughStableLauncher)
            {
                ClosePhase = WindowClosePhase.HandingOff;
                if (!await TryCompleteStableLauncherHandoffAsync())
                {
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Window close attempt failed: {0}", exception);
        }
        finally
        {
            if (ClosePhase != WindowClosePhase.Open)
            {
                PostFinalClose();
            }
        }
    }

    private void PostFinalClose()
    {
        if (_finalClosePosted || ClosePhase == WindowClosePhase.Closed)
        {
            return;
        }
        _finalClosePosted = true;
        _preloadSession.StopAcceptingAndRevoke();
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.RunSession.RevokeActiveRun();
        }
        _windowPublication.Revoke();
        ClosePhase = WindowClosePhase.Closing;
        Dispatcher.UIThread.Post(() =>
        {
            _internalFinalClose = true;
            try
            {
                Close();
            }
            finally
            {
                _internalFinalClose = false;
            }
        });
    }

    /// <summary>Undoes a close whose launcher handoff failed: the same window accepts work again.</summary>
    private void ReopenWindowAfterFailedHandoff()
    {
        CancellationTokenSource previousSession = _startupLoadCancellation;
        previousSession.Cancel();
        _preloadSession.StopAcceptingAndRevoke();
        _startupLoadCancellation = new();
        RetireSession(previousSession);
        OptionalPreloadStatusHost.DataContext = null;
        _reportHistoryPersistence.Reopen();
        _shellPreferencePersistence.Reopen();
        _localStateSealed = false;
        if (DataContext is MainWindowViewModel dirtyViewModel)
        {
            if (_preferenceChangedWhileSealed)
            {
                LaunchCoordinator.Persistence.QueueLocalState(() => _shellPreferencePersistence.Queue(dirtyViewModel.ExportShellPreferences()));
                _preferenceChangedWhileSealed = false;
            }
            if (_historyChangedWhileSealed)
            {
                LaunchCoordinator.Persistence.QueueLocalState(() => _reportHistoryPersistence.Queue(dirtyViewModel.Reports.ExportReportHistory()));
                _historyChangedWhileSealed = false;
            }
        }
        _isCloseFlushDone = false;
        _isExitConfirmed = false;
        // A later Close is an ordinary exit. Only a new Settings activation or Retry
        // can request another launcher handoff.
        _restartThroughStableLauncher = false;
        _closeAfterFailedHandoff = false;
        ClosePhase = WindowClosePhase.Open;
        _finalClosePosted = false;
        IsEnabled = true;
        _windowPublication.Resume();
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.RunSession.PublishCurrentState();
            viewModel.Merge.InspectionLifecycles.ForEach(lifecycle => lifecycle.PublishCurrentState());
            viewModel.Replace.InspectionLifecycles.ForEach(lifecycle => lifecycle.PublishCurrentState());
            viewModel.ShowVersionRecovery();
        }
        if (_deferredActivationRequested)
        {
            _deferredActivationRequested = false;
            if (DataContext is MainWindowViewModel deferredViewModel &&
                deferredViewModel.Settings.CanRetryPendingActivation)
            {
                _restartThroughStableLauncher = true;
                Dispatcher.UIThread.Post(Close);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        ClosePhase = WindowClosePhase.Closed;
        if (DataContext is MainWindowViewModel closedViewModel)
        {
            closedViewModel.PropertyChanged -= ViewModel_OnPropertyChanged;
            closedViewModel.Reports.PropertyChanged -= Reports_OnPropertyChanged;
            closedViewModel.UiEventFailureReported -= ViewModel_OnUiEventFailureReported;
            closedViewModel.Settings.UpdateSourceBrowseRequested -= Settings_UpdateSourceBrowseRequested;
            closedViewModel.Settings.ActivationRequested -= Settings_ActivationRequested;
        }

        _reportToastHoldTimer.Stop();
        _reportToastFadeTimer.Stop();
        _reportToastHoldTimer.Tick -= ReportToastHoldTimer_OnTick;
        _reportToastFadeTimer.Tick -= ReportToastFadeTimer_OnTick;
        base.OnClosed(e);
        Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        ClosePhase = WindowClosePhase.Closed;
        Dispatcher.UIThread.UnhandledException -= Dispatcher_OnUnhandledException;
        _windowPublication.Revoke();
        _localStateSave.Detach();
        _startupLoadCancellation.Cancel();
        _preloadSession.StopAcceptingAndRevoke();
        RetireSession(_startupLoadCancellation);
        GC.SuppressFinalize(this);
    }

    private async Task DrainAdmittedWindowWorkAsync(
        MainWindowViewModel viewModel,
        CancellationToken stopDrain)
    {
        while (!stopDrain.IsCancellationRequested)
        {
            var batch = Task.WhenAll(CaptureWindowWork(viewModel));
            try
            {
                await batch.WaitAsync(stopDrain);
            }
            catch (OperationCanceledException) when (stopDrain.IsCancellationRequested)
            {
                _ = ObserveFaultAsync(batch);
                return;
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Admitted window work failed during drain: {0}", exception);
            }
            if (CaptureWindowWork(viewModel).All(static task => task.IsCompleted))
            {
                return;
            }
        }
    }

    private Task[] CaptureWindowWork(MainWindowViewModel viewModel)
    {
        var tasks = new List<Task>(_sessionTasks)
        {
            viewModel.RunSession.ActiveRunCompletion,
            viewModel.Settings.WhenOperationsIdleAsync(),
            viewModel.Reports.WhenSavesIdleAsync(),
            viewModel.Merge.WhenRuleSavesIdleAsync(),
            viewModel.LoadedHexEditorWorkspace?.WhenSavesIdleAsync() ?? Task.CompletedTask,
        };
        viewModel.Merge.InspectionLifecycles.ForEach(lifecycle => tasks.Add(lifecycle.ActiveTask));
        viewModel.Replace.InspectionLifecycles.ForEach(lifecycle => tasks.Add(lifecycle.ActiveTask));
        if (viewModel.Reports.RelocalizationTask is { } relocalization)
        {
            tasks.Add(relocalization);
        }
        if (viewModel.Reports.OpenReportHistoryEntryAsyncCommand.ExecutionTask is { } history)
        {
            tasks.Add(history);
        }
        return [.. tasks];
    }

    private static void ObserveCloseAttempt(Task attempt)
    {
        _ = attempt.ContinueWith(completed =>
            System.Diagnostics.Trace.TraceError("Window close attempt escaped: {0}", completed.Exception),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    private async Task WaitWithinCloseDeadlineAsync(Task work)
    {
        _ = await Task.WhenAny(work, CloseDeadlineFactory(TimeSpan.FromSeconds(5)));
        _ = ObserveFaultAsync(work);
    }

    private void ObserveSessionTask(Task task)
    {
        _sessionTasks.Add(task);
        _ = ObserveFaultAsync(task);
    }

    private static async Task ObserveFaultAsync(Task task)
    {
        // Observe late faults without delaying close or posting back to the dispatcher.
        await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private void RetireSession(CancellationTokenSource source)
    {
        Task[] users = [.. _sessionTasks];
        _sessionTasks.Clear();
        bool releasePreload = !_preloadReleaseScheduled;
        _preloadReleaseScheduled = true;
        _ = ObserveAndReleaseSessionAsync(source, users, releasePreload);
    }

    private async Task ObserveAndReleaseSessionAsync(
        CancellationTokenSource source,
        Task[] users,
        bool releasePreload)
    {
        try
        {
            Task[] owned = releasePreload ? [.. users, _preloadSession.AllUsersSettled] : users;
            await Task.WhenAll(owned);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Window session work failed during release: {0}", exception);
        }
        finally
        {
            ReleaseSessionResource(source, "Window session cancellation");
            if (releasePreload)
            {
                ReleaseSessionResource(_preloadSession, "Preload");
            }
        }
    }

    private static void ReleaseSessionResource(IDisposable resource, string name)
    {
        try
        {
            resource.Dispose();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("{0} release failed: {1}", name, exception);
        }
    }
}

/// <summary>One window's reversible publication gate for admitted, noncancelled UI work.</summary>
internal sealed class WindowPublicationLease
{
    private readonly Lock _gate = new();
    private TaskCompletionSource _changed = NewSignal();
    private bool _suspended;
    private bool _revoked;

    internal bool CanPublish
    {
        get
        {
            lock (_gate)
            {
                return !_suspended && !_revoked;
            }
        }
    }

    internal void Suspend()
    {
        lock (_gate)
        {
            if (!_revoked)
            {
                _suspended = true;
            }
        }
    }

    internal void Resume()
    {
        lock (_gate)
        {
            if (_revoked || !_suspended)
            {
                return;
            }
            _suspended = false;
            TaskCompletionSource previous = _changed;
            _changed = NewSignal();
            previous.SetResult();
        }
    }

    internal void Revoke()
    {
        lock (_gate)
        {
            if (_revoked)
            {
                return;
            }
            _revoked = true;
            _changed.SetResult();
        }
    }

    internal async Task<bool> WaitToPublishAsync(Func<bool> operationValid, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operationValid);
        while (true)
        {
            Task wake;
            lock (_gate)
            {
                if (_revoked || cancellationToken.IsCancellationRequested)
                {
                    return false;
                }
                if (!_suspended)
                {
                    return operationValid();
                }
                wake = _changed.Task;
            }
            try
            {
                await wake.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
        }
    }

    private static TaskCompletionSource NewSignal()
    {
        return new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
