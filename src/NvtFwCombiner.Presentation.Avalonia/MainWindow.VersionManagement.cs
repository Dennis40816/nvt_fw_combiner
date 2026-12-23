using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using ManagedApplicationStartupResult = Nvt.Core.Launcher.Coordination.ManagedApplicationStartupResult;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using Nvt.Core.Launcher.Transport;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    private bool _restartThroughStableLauncher;
    private bool _stableLauncherStarted;
    private bool _hasFailedStableLauncherHandoff;
    private bool _closeAfterFailedHandoff;

    private async Task ReportManagedApplicationReadyAsync(CancellationToken cancellationToken)
    {
        if (_hostServices.ManagedApplicationStartup is not { } startup)
        {
            return;
        }
        ManagedApplicationStartupResult result = await startup.CompleteStartupAsync(cancellationToken, isReadOnly: !LaunchCoordinator.Persistence.AllowLocalStateWrites);
        if (CurrentVersionWindow(cancellationToken) is { } viewModel)
        {
            viewModel.Settings.ApplyVersionSnapshot(result.Snapshot);
            viewModel.Settings.SetSourceChecking(LaunchCoordinator.StartVersionDiscovery && result.Snapshot.State?.UpdateSource is not null);
        }
    }

    private MainWindowViewModel? CurrentVersionWindow(CancellationToken token)
    {
        return token.IsCancellationRequested ? null : DataContext as MainWindowViewModel;
    }

    internal async Task RunVersionDiscoveryAfterReadyAsync(CancellationToken cancellationToken)
    {
        if (_hostServices.VersionManagement is not { } versionManagement) { return; }

        VersionManagementSnapshot snapshot;
        try
        {
            snapshot = await versionManagement.CheckAsync(isAutomatic: true, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            CurrentVersionWindow(cancellationToken)?.Settings.SetSourceChecking(false);
        }

        if (CurrentVersionWindow(cancellationToken) is not { } viewModel) { return; }
        viewModel.Settings.ApplyVersionSnapshot(snapshot);
        if (SettingsViewModel.HasVersionInventory(snapshot) &&
            (snapshot.ShouldPromptForUpdate || snapshot.State?.RetentionReviewDue == true))
        {
            viewModel.OpenSettingsCommand.Execute(null);
        }
    }

    private void Settings_UpdateSourceBrowseRequested(object? sender, EventArgs e)
    {
        UiEvents.Run(this, () => BrowseUpdateSourceAsync(sender, StorageProvider));
    }

    internal async Task BrowseUpdateSourceAsync(object? sender, IStorageProvider storageProvider)
    {
        CancellationToken sessionToken = _startupLoadCancellation.Token;
        if (sender is not SettingsViewModel settings || DataContext is not MainWindowViewModel viewModel ||
            !CanBrowse() || settings.BeginUpdateSourceBrowse() is not { } generation)
        {
            return;
        }
        IReadOnlyList<IStorageFolder> folders = await storageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions { AllowMultiple = false, Title = settings.UpdateSourceHeading });
        if (CanBrowse() && folders.Count == 1 && folders[0].TryGetLocalPath() is { } path)
        {
            settings.SetUpdateSourceDraft(path, generation);
        }

        bool CanBrowse()
        {
            return ClosePhase == WindowClosePhase.Open && !sessionToken.IsCancellationRequested &&
                ReferenceEquals(DataContext, viewModel) && ReferenceEquals(viewModel.Settings, settings) && viewModel.IsSettingsModalOpen;
        }
    }

    private void Settings_ActivationRequested(object? sender, EventArgs e)
    {
        if (ClosePhase is WindowClosePhase.Closing or WindowClosePhase.Closed)
        {
            return;
        }
        RequestStableLauncherRestart();
        if (ClosePhase is WindowClosePhase.Draining or WindowClosePhase.Sealing)
        {
            return;
        }
        if (ClosePhase is WindowClosePhase.HandingOff or WindowClosePhase.Recovering)
        {
            _deferredActivationRequested = true;
            return;
        }
        if (ClosePhase == WindowClosePhase.Open)
        {
            Close();
        }
    }

    internal void RequestStableLauncherRestart()
    {
        if (!_closeAfterFailedHandoff)
        {
            _restartThroughStableLauncher = true;
        }
    }

    internal async Task<bool> TryCompleteStableLauncherHandoffAsync()
    {
        bool started;
        try
        {
            started = await TryStartStableLauncherAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Stable launcher handoff failed: {0}", exception);
            started = false;
        }
        if (!started)
        {
            await ReportStableLauncherHandoffFailureAsync();
        }
        return started;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The late launcher observer owns cancellation disposal after the start task settles.")]
    private async Task<bool> TryStartStableLauncherAsync()
    {
        if (!_restartThroughStableLauncher ||
            _stableLauncherStarted ||
            _hostServices.StableLauncherHandoff is not { } handoff)
        {
            return false;
        }
        Task deadline = CloseDeadlineFactory(TimeSpan.FromSeconds(5));
        if (deadline.IsCompleted)
        {
            return false;
        }
        var cancellation = new CancellationTokenSource();
        CancellationToken startToken = cancellation.Token;
        using var stopDeadlineObserver = new CancellationTokenSource();
        Task deadlineObserver = CancelLauncherAtDeadlineAsync(
            deadline, cancellation, stopDeadlineObserver.Token);
        Task<StableLauncherStartResult>? start = null;
        try
        {
            start = Task.Run(() => handoff.TryStartLauncherAsync(startToken).AsTask(), startToken);
            if (await Task.WhenAny(start, deadline) != start || deadline.IsCompleted)
            {
                cancellation.Cancel();
                return false;
            }
            StableLauncherStartResult result = await start;
            _stableLauncherStarted = result.IsStarted;
            if (!result.IsStarted)
            {
                System.Diagnostics.Trace.TraceError(
                    "Stable launcher handoff failed: {0}, exit code: {1}",
                    result.Outcome,
                    result.ExitCode);
            }
            return result.IsStarted;
        }
        finally
        {
            try
            {
                stopDeadlineObserver.Cancel();
                await deadlineObserver;
            }
            finally
            {
                if (start is null)
                {
                    cancellation.Dispose();
                }
                else
                {
                    // Late I/O retains its cancellation source until the actual launcher call settles.
                    _ = ObserveLateCompletionAsync(start, cancellation, "stable launcher work");
                }
            }
        }
    }

    private static async Task ObserveLateCompletionAsync(Task work, CancellationTokenSource cancellation, string operation)
    {
        try
        {
            await work.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Late {0} failed: {1}", operation, exception);
        }
        finally
        {
            cancellation.Dispose();
        }
    }

    private static async Task CancelLauncherAtDeadlineAsync(
        Task deadline, CancellationTokenSource cancellation, CancellationToken stop)
    {
        try
        {
            await deadline.WaitAsync(stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return;
        }
        catch (Exception)
        {
            // A failed host deadline must still revoke launcher admission.
        }
        cancellation.Cancel();
    }

    private async Task ReportStableLauncherHandoffFailureAsync()
    {
        _hasFailedStableLauncherHandoff = true;
        if (ClosePhase == WindowClosePhase.HandingOff)
        {
            ClosePhase = WindowClosePhase.Recovering;
        }
        if (DataContext is MainWindowViewModel recoveryViewModel)
        {
            recoveryViewModel.Settings.MarkPendingRecoveryUnknown();
            var recoveryCancellation = new CancellationTokenSource();
            Task<PendingActivationRecoveryStatus> recovery =
                recoveryViewModel.Settings.HandleLauncherHandoffFailureAsync(recoveryCancellation.Token);
            try
            {
                Task first = await Task.WhenAny(recovery, CloseDeadlineFactory(TimeSpan.FromSeconds(5)));
                if (first == recovery)
                {
                    _ = await recovery;
                }
                else
                {
                    recoveryCancellation.Cancel();
                    recoveryViewModel.Settings.MarkPendingRecoveryUnknown();
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Pending activation recovery failed: {0}", exception);
                recoveryCancellation.Cancel();
                recoveryViewModel.Settings.MarkPendingRecoveryUnknown();
            }
            _ = ObserveLateCompletionAsync(recovery, recoveryCancellation, "pending activation recovery");
        }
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
        _isReportHistoryPersistenceComplete = false;
        _isReportHistoryClosePending = false;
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
            viewModel.Settings.PublishPendingRecoveryStatus();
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
}
