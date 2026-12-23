using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Shell;
using Nvt.Core.Persistence;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Main desktop window for the firmware combiner UI.</summary>
public sealed partial class MainWindow : Window, IDisposable
{
    private readonly DispatcherTimer _reportToastHoldTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _reportToastFadeTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly LatestSnapshotPersistenceCoordinator<IReadOnlyList<ReportHistorySnapshot>>
        _reportHistoryPersistence;
    private readonly LatestSnapshotPersistenceCoordinator<ShellPreferenceSnapshot>
        _shellPreferencePersistence;
    private readonly LocalStateSaveNoticeViewModel _localStateSave;
    private CancellationTokenSource _startupLoadCancellation = new();
    private readonly ForegroundLoadingState _preloadLoading;
    private readonly ShellPreloadSession _preloadSession;
    private readonly PresentationHostServices _hostServices;
    private readonly UiLaunchOptions _launchOptions;
    private readonly StartupTraceSession _startupTrace;
    private bool _isStartupShellEnabled;
    private bool _isReportHistoryClosePending;
    private bool _isReportHistoryPersistenceComplete;
    private bool _localStateSealed;
    private bool _preferenceChangedWhileSealed;
    private bool _historyChangedWhileSealed;
    private (Control Target, NavigationMethod Method)? _navigationReturnFocus;
    private bool _isExitConfirmed;
    private bool _isDisposed;
    private bool _isStartupLoadStarted;
    private bool _isStartupDurationReported;
    internal DesktopLaunchCoordinator LaunchCoordinator { get; }

    /// <summary>Initializes the XAML loader constructor; production supplies explicit startup state.</summary>
    public MainWindow()
        : this(
            UiLaunchOptions.Empty,
            StartupTraceSession.Disabled,
            App.HostServices ?? throw new InvalidOperationException("Presentation host services are not configured."),
            ShellPreferenceSnapshot.Default)
    {
    }

    internal MainWindow(
        UiLaunchOptions launchOptions,
        StartupTraceSession startupTrace,
        PresentationHostServices hostServices,
        ShellPreferenceSnapshot startupPreferences,
        string? preferencesReadError = null)
    {
        ArgumentNullException.ThrowIfNull(launchOptions);
        ArgumentNullException.ThrowIfNull(startupTrace);
        ArgumentNullException.ThrowIfNull(hostServices);
        ArgumentNullException.ThrowIfNull(startupPreferences);
        _launchOptions = launchOptions;
        _isStartupInputLoading = launchOptions.HasStartupInputs;
        _startupTrace = startupTrace;
        _hostServices = hostServices;
        string reportHistoryPath = ReportHistoryFileStore.PathIn(hostServices.LocalStateDirectory);
        string shellPreferencesPath = ShellPreferenceFileStore.PathIn(hostServices.LocalStateDirectory);
        _reportHistoryPersistence = new(
            (snapshots, cancellationToken) => ReportHistoryFileStore.SaveAsync(
                hostServices.LocalFiles,
                reportHistoryPath,
                snapshots,
                cancellationToken),
            snapshots => [.. snapshots],
            (failure, generation) => PostLocalStateSaveOutcome(
                LocalStateSaveTarget.ReportHistory, failure, generation, IsReportHistoryGenerationCurrent));
        _shellPreferencePersistence = new(
            (snapshot, cancellationToken) => ShellPreferenceFileStore.SaveAsync(
                hostServices.LocalFiles,
                shellPreferencesPath,
                snapshot,
                cancellationToken),
            static snapshot => snapshot,
            (failure, generation) => PostLocalStateSaveOutcome(
                LocalStateSaveTarget.Preferences, failure, generation, IsShellPreferenceGenerationCurrent));
        _startupTrace.Mark("main-window-constructor.started");

        InitializeComponent();
        _startupTrace.Mark("main-window-xaml.ready");
        _reportToastHoldTimer.Tick += ReportToastHoldTimer_OnTick;
        _reportToastFadeTimer.Tick += ReportToastFadeTimer_OnTick;
        MainWindowViewModel viewModel = CreateStartupViewModel(_hostServices, startupPreferences);
        viewModel.Settings.WindowPublication = _windowPublication;
        viewModel.Reports.WindowPublication = _windowPublication;
        viewModel.WorkflowSession.WindowPublication = _windowPublication;
        viewModel.Merge.WindowPublication = _windowPublication;
        viewModel.Replace.WindowPublication = _windowPublication;
        viewModel.Merge.InspectionLifecycles.ForEach(
            lifecycle => lifecycle.WindowPublication = _windowPublication);
        viewModel.Replace.InspectionLifecycles.ForEach(
            lifecycle => lifecycle.WindowPublication = _windowPublication);
        viewModel.Settings.SetWindowPublication(() => !_isDisposed && IsEnabled && !_isReportHistoryClosePending);
        viewModel.RunSession.SetWindowPublication(() => !_isDisposed && !_isReportHistoryPersistenceComplete);
        viewModel.RunSession.SetWindowAdmission(() => ClosePhase == WindowClosePhase.Open);
        _localStateSave = new(() => viewModel.Text, viewModel.MessageCenter);
        _localStateSave.Attach(LocalStateSaveTarget.ReportHistory, _reportHistoryPersistence.TryRetry);
        _localStateSave.Attach(LocalStateSaveTarget.Preferences, _shellPreferencePersistence.TryRetry);
        _localStateSave.ObserveRead(LocalStateSaveTarget.Preferences, shellPreferencesPath, preferencesReadError);
        LocalStateSaveNoticeHost.DataContext = _localStateSave;
        viewModel.Settings.UpdateSourceBrowseRequested += Settings_UpdateSourceBrowseRequested;
        viewModel.Settings.ActivationRequested += Settings_ActivationRequested;
        _preloadSession = new(
            stage => PresentPreloadStage(viewModel, stage),
            viewModel.Text,
            _launchOptions.HasStartupReportStage);
        LaunchCoordinator = new(this, launchOptions, startupTrace, hostServices, _preloadSession, viewModel, ConfirmExit);
        viewModel.Reports.Persistence = LaunchCoordinator.Persistence;
        _preloadLoading = new(RetryStartupPreloadAsync, CancelStartupAsync);
        _preloadSession.SetReducedMotion(viewModel.IsReducedMotionEnabled);
        _startupTrace.Mark("shell-view-model.created");
        _preloadLoading.SetReducedMotion(viewModel.IsReducedMotionEnabled);
        ShellInteractionHost.IsEnabled = false;
        _preloadLoading.Begin(
            viewModel.Text.CatalogLoadingTitle,
            $"{_preloadSession.CatalogStage.PositionLabel} · {viewModel.Text.CatalogLoadingDetail}",
            progress: 0,
            viewModel.Text.CancelStartupLabel);
        CatalogLoadingSurfaceHost.DataContext = _preloadLoading;
        OptionalPreloadStatusHost.DataContext = _preloadSession;
        _startupTrace.Mark("shell-preferences.applied");
        DataContext = viewModel;
        _startupTrace.Mark("shell-data-context.assigned");
        ApplyDeferredShellContent(viewModel);
        _startupTrace.Mark("shell-initial-content.ready");
        ApplyThemePreference(viewModel.SelectedTheme);
        _startupTrace.Mark("shell-theme.applied");

        viewModel.PropertyChanged += ViewModel_OnPropertyChanged;
        viewModel.Reports.PropertyChanged += Reports_OnPropertyChanged;
        viewModel.UiEventFailureReported += ViewModel_OnUiEventFailureReported;
        _startupTrace.Mark("shell-notifications.ready");
        Dispatcher.UIThread.UnhandledException += Dispatcher_OnUnhandledException;

        _startupTrace.Mark("main-window-constructor.completed");
    }

    private void Dispatcher_OnUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        UiEvents.RecoverCommandFailure(this, e);
    }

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
            _isExitConfirmed = true;
            _closeAfterFailedHandoff = !_restartThroughStableLauncher;
        }

        if (!_isExitConfirmed && !_restartThroughStableLauncher && DataContext is MainWindowViewModel selectedViewModel &&
            selectedViewModel.HasSelectedFiles)
        {
            selectedViewModel.Navigation.RequestExitConfirmation(ConfirmExit);
            base.OnClosing(e);
            return;
        }

        _isExitConfirmed = true;
        ClosePhase = WindowClosePhase.Draining;
        _isReportHistoryClosePending = true;
        IsEnabled = false;
        CloseAttempt = RunCloseAttemptAsync();
        ObserveCloseAttempt(CloseAttempt);
        base.OnClosing(e);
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

    /// <inheritdoc />
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        WindowState = WindowState.Maximized;
        _startupTrace.Mark("main-window.opened");
        if (_isStartupLoadStarted || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        _isStartupLoadStarted = true;
        CancellationToken startupCancellation = _startupLoadCancellation.Token;
        CatalogLoadingSurfaceHost.Content = _preloadLoading;
        StartupWork = LaunchCoordinator.GuardStartup(RunStartupAfterOpenedAsync(viewModel, startupCancellation), startupCancellation);
        ObserveSessionTask(StartupWork);
    }

    private async Task RunStartupAfterOpenedAsync(
        MainWindowViewModel viewModel,
        CancellationToken startupCancellation)
    {
        await Task.Yield();
        try
        {
            await RunStartupPreloadAsync(viewModel, startupCancellation);
        }
        catch (OperationCanceledException) when (startupCancellation.IsCancellationRequested)
        {
            CompleteStartupTrace("startup-warmup.cancelled");
            LaunchCoordinator.CaptureSession.CompleteCapture(70, "preload", "Startup was cancelled.");
        }
        catch (Exception exception)
        {
            Trace.TraceError("Startup preload failed: {0}", exception);
            CompleteStartupTrace("startup-warmup.failed");
            LaunchCoordinator.CaptureSession.CompleteCapture(70, "preload", exception.Message);
        }
    }

    private async Task RunStartupPreloadAsync(
        MainWindowViewModel viewModel,
        CancellationToken startupCancellation)
    {
        if (!await RunRequiredPreloadAsync(viewModel, startupCancellation))
        {
            return;
        }

        await LaunchCoordinator.BeforeInputsAsync(() => LoadStartupInputsAsync(viewModel, startupCancellation), startupCancellation);
        if (startupCancellation.IsCancellationRequested) { return; }
        ReportStartupDuration(viewModel);
        await ReportManagedApplicationReadyAsync(startupCancellation);
        if (startupCancellation.IsCancellationRequested) { return; }
        if (LaunchCoordinator.StartVersionDiscovery) { ObserveSessionTask(RunVersionDiscoveryAfterReadyAsync(startupCancellation)); }

        try
        {
            await LaunchCoordinator.RunOptionalStagesAsync(work => _preloadSession.RunOptionalStagesAsync(work, startupCancellation),
                new(
                    () =>
                    {
                        ApplyLaunchPage(viewModel, _launchOptions);
                        _startupTrace.Mark("startup-launch-page.ready");
                    },
                    async cancellationToken =>
                    {
                        string path = ReportHistoryFileStore.PathIn(_hostServices.LocalStateDirectory);
                        string? readError = null;
                        bool historyLoaded = false;
                        try
                        {
                            RequireStartupPublication(await viewModel.Reports.LoadReportHistoryAsync(
                                async token =>
                                {
                                    (IReadOnlyList<ReportHistorySnapshot> snapshots, string? error) =
                                        await ReportHistoryFileStore.LoadAsync(_hostServices.LocalFiles, path, token);
                                    readError = error;
                                    return snapshots;
                                },
                                cancellationToken));
                            historyLoaded = true;
                        }
                        finally
                        {
                            // Also shown when the load fails, is superseded or is cancelled.
                            await Dispatcher.UIThread.InvokeAsync(
                                () => PublishStartupInputFailure(viewModel, historyLoaded));
                        }
                        if (readError is not null)
                        {
                            // Restore republishes history and queues a save of its empty fallback. Present the
                            // read outcome after that save, so it cannot immediately erase or replace the notice.
                            await _reportHistoryPersistence.WaitForIdleAsync().WaitAsync(cancellationToken);
                        }
                        await Dispatcher.UIThread.InvokeAsync(
                            () => _localStateSave.ObserveRead(LocalStateSaveTarget.ReportHistory, path, readError),
                            DispatcherPriority.Background, cancellationToken);
                    },
                    _launchOptions.HasStartupReportStage
                        ? (progress, cancellationToken) => ApplyStartupReportAsync(
                            viewModel,
                            _hostServices.LocalFiles,
                            _launchOptions,
                            progress,
                            cancellationToken)
                        : null,
                    async cancellationToken =>
                    {
                        await viewModel.MessageCenter.RefreshAfterStartupAsync(cancellationToken);
                        if (viewModel.IsSettingsModalOpen)
                        {
                            viewModel.Settings.Refresh(viewModel.Text);
                        }
                    },
                    (progress, isCurrent, cancellationToken) => WarmDeferredShellAsync(
                        viewModel,
                        progress,
                        isCurrent,
                        cancellationToken),
                    viewModel.MessageCenter.RefreshExternalEnvironmentAfterStartupAsync),
                startupCancellation);
            ShellPreloadStageState history = _preloadSession.Stage(ShellPreloadSession.HistoryStageId).State;
            bool hasStartupReport = _launchOptions.HasStartupReportStage;
            ShellPreloadStageState report = hasStartupReport
                ? _preloadSession.Stage(ShellPreloadSession.ReportStageId).State
                : ShellPreloadStageState.Succeeded;
            ShellPreloadStageState diagnostics = _preloadSession.Stage(ShellPreloadSession.DiagnosticsStageId).State;
            ShellPreloadStageState externalEnvironment = _preloadSession.Stage(
                ShellPreloadSession.ExternalEnvironmentStageId).State;
            if (history == ShellPreloadStageState.Succeeded &&
                (!hasStartupReport || report == ShellPreloadStageState.Succeeded))
            {
                _startupTrace.Mark("startup-launch-options.ready");
            }
            if (diagnostics == ShellPreloadStageState.Succeeded)
            {
                _startupTrace.Mark("startup-warmup.catalogs.ready");
            }

            ShellPreloadStageState[] optionals = [history, report, diagnostics, externalEnvironment,
                _preloadSession.Stage(ShellPreloadSession.ViewsStageId).State];
            string terminal = optionals.Any(static state => state is
                ShellPreloadStageState.Failed or ShellPreloadStageState.DependencyBlocked or
                ShellPreloadStageState.Pending or ShellPreloadStageState.Running)
                ? "startup-warmup.failed"
                : optionals.Contains(ShellPreloadStageState.Cancelled)
                    ? "startup-warmup.cancelled"
                    : "startup-warmup.completed";
            CompleteStartupTrace(terminal);
        }
        catch (OperationCanceledException) when (startupCancellation.IsCancellationRequested)
        {
            CompleteStartupTrace("startup-warmup.cancelled");
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Deferred shell warm-up did not complete: {0}", exception.Message);
            CompleteStartupTrace("startup-warmup.failed");
        }
    }

    private async Task<bool> RunRequiredPreloadAsync(
        MainWindowViewModel viewModel,
        CancellationToken startupCancellation)
    {
        if (viewModel.WorkflowSession.IsCanonicalCatalogReady)
        {
            _startupTrace.MarkProfileAdmission(_hostServices.SystemInformation.BuiltInProfileAdmission);
            _preloadSession.AdoptReadyCatalog();
            return true;
        }

        if (_preloadSession.CatalogStage.CurrentAttempt is not null && !_preloadSession.CanRetryCatalog)
        {
            return false;
        }

        try
        {
            CapabilityCatalogReloadResult reload = await _preloadSession.RunCatalogAsync(
                _hostServices.CanonicalCatalogLoader,
                async cancellationToken => await Dispatcher.UIThread.InvokeAsync(
                    viewModel.PublishCanonicalCatalogState,
                    DispatcherPriority.Render,
                    cancellationToken),
                retry: _preloadSession.CatalogStage.CurrentAttempt is not null,
                startupCancellation);
            _startupTrace.MarkProfileAdmission(_hostServices.SystemInformation.BuiltInProfileAdmission);
            if (!reload.Succeeded)
            {
                _startupTrace.Mark("startup-warmup.catalog-load.failed");
                return false;
            }

            _startupTrace.Mark("startup-warmup.catalog-state.applied");
            return true;
        }
        catch (OperationCanceledException) when (startupCancellation.IsCancellationRequested)
        {
            _startupTrace.MarkProfileAdmission(_hostServices.SystemInformation.BuiltInProfileAdmission);
            CompleteStartupTrace("startup-warmup.cancelled");
            return false;
        }
        catch (Exception exception) when (_launchOptions.CapturePath is null)
        {
            Trace.TraceWarning("Canonical catalog warm-up did not complete: {0}", exception.Message);
            _startupTrace.MarkProfileAdmission(_hostServices.SystemInformation.BuiltInProfileAdmission);
            _startupTrace.Mark("startup-warmup.catalog-load.failed");
            return false;
        }
    }

    private Task RetryStartupPreloadAsync()
    {
        return !_isDisposed && DataContext is MainWindowViewModel viewModel
            ? RunStartupPreloadAsync(viewModel, _startupLoadCancellation.Token)
            : Task.CompletedTask;
    }

    private void CompleteStartupTrace(string terminal)
    {
        _ = _startupTrace.Complete(terminal, _preloadSession.Stages);
    }

    private Task CancelStartupAsync()
    {
        Task drain = _preloadSession.CancelAndDrainAsync();
        Close();
        return drain;
    }

    private void PresentPreloadStage(
        MainWindowViewModel viewModel,
        ShellPreloadStageSnapshot stage)
    {
        if (!stage.IsRequired)
        {
            return;
        }

        bool succeeded = stage.CurrentAttempt?.State == ShellPreloadStageState.Succeeded;
        CommitRequiredStagePresentation(
            succeeded,
            _isStartupShellEnabled,
            enabled =>
            {
                _isStartupShellEnabled = enabled;
                ApplyShellInteractionState(viewModel);
            },
            () => Dispatcher.UIThread.Post(
                () => _ = ShellInteractionHost.Focus(),
                DispatcherPriority.Input),
            () => ApplyPreloadStage(_preloadSession, _preloadLoading, viewModel.Text, stage));
    }

    internal static void CommitRequiredStagePresentation(
        bool succeeded,
        bool shellWasEnabled,
        Action<bool> setShellEnabled,
        Action restoreFocus,
        Action presentLoadingState)
    {
        setShellEnabled(succeeded);
        if (succeeded && !shellWasEnabled)
        {
            restoreFocus();
        }
        presentLoadingState();
    }

    internal static void ApplyPreloadStage(
        ShellPreloadSession session,
        ForegroundLoadingState loading,
        ShellTextResources text,
        ShellPreloadStageSnapshot stage)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(loading);
        ArgumentNullException.ThrowIfNull(text);
        ShellPreloadAttemptSnapshot? attempt = stage.CurrentAttempt;
        if (attempt is null || session.CatalogStage.CurrentAttempt?.Identity != attempt.Identity)
        {
            return;
        }

        string prefix = $"{stage.Index} / {stage.Count} · ";
        if (attempt.State == ShellPreloadStageState.Failed)
        {
            loading.Fail(
                text.CatalogLoadingFailedTitle,
                prefix + text.CatalogLoadingFailedDetail,
                text.RetryLabel,
                text.CancelStartupLabel);
            return;
        }
        if (attempt.State is ShellPreloadStageState.Succeeded or ShellPreloadStageState.Cancelled)
        {
            loading.Complete();
            return;
        }

        string phase = attempt.Progress == 1
            ? text.CatalogApplyingDetail
            : attempt.Progress is > 0 ? text.CatalogMaterializingDetail : text.CatalogLoadingDetail;
        string detail = prefix + phase;
        double progress = attempt.Progress ?? 0;
        if (!loading.IsRunning)
        {
            loading.Begin(text.CatalogLoadingTitle, detail, progress, text.CancelStartupLabel);
            return;
        }

        bool announce = detail != loading.Detail ||
            (int)(progress * 10) != (int)((loading.Progress ?? 0) * 10);
        loading.ReportProgress(progress, detail, announce);
    }

    private void OptionalPreloadRetryButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, () => RetryOptionalPreloadAsync(sender));
    }

    private async Task RetryOptionalPreloadAsync(object? sender)
    {
        if (sender is Button { Tag: string stageId })
        {
            Task<bool> retry = _preloadSession.TryRetryOptionalAsync(stageId, _startupLoadCancellation.Token);
            _ = OptionalPreloadFocusTarget.Focus(NavigationMethod.Tab);
            _ = await retry;
        }
    }

    private void OptionalPreloadSkipButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string stageId })
        {
            _ = _preloadSession.TrySkipOptional(stageId);
            _ = OptionalPreloadFocusTarget.Focus(NavigationMethod.Tab);
        }
    }

    private void OptionalPreloadCancelButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, CancelOptionalPreloadAsync);
    }

    private async Task CancelOptionalPreloadAsync()
    {
        Task cancellation = _preloadSession.CancelOptionalsAndDrainAsync();
        _ = OptionalPreloadFocusTarget.Focus(NavigationMethod.Tab);
        await cancellation;
    }

    private void ViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        ApplyDeferredShellContent(viewModel);
        OutputDeliveryModal?.RetryPendingFocusRestore();

        if (e.PropertyName == nameof(MainWindowViewModel.IsFreeOfBlockingSurface))
        {
            ApplyShellInteractionState(viewModel);
        }

        if (e.PropertyName == nameof(MainWindowViewModel.SelectedTheme))
        {
            ApplyThemePreference(viewModel.SelectedTheme);
        }

        if (e.PropertyName is nameof(MainWindowViewModel.SelectedLanguage) or
            nameof(MainWindowViewModel.IsReducedMotionEnabled))
        {
            RefreshPreloadPresentation(viewModel);
        }

        if (e.PropertyName == nameof(MainWindowViewModel.Text))
        {
            _localStateSave.ApplyLanguageChanged();
        }

        if (IsShellPreferenceProperty(e.PropertyName))
        {
            if (_localStateSealed)
            {
                _preferenceChangedWhileSealed = true;
            }
            else if (!_isDisposed)
            {
                LaunchCoordinator.Persistence.QueueLocalState(() => _shellPreferencePersistence.Queue(viewModel.ExportShellPreferences()));
            }
        }

    }

    private void ApplyShellInteractionState(MainWindowViewModel viewModel)
    {
        // Disabling the shell clears its focus before the deferred confirmation can capture it.
        if (viewModel.Navigation.IsNavigationClearConfirmationOpen && ShellInteractionHost.IsKeyboardFocusWithin &&
            FocusManager?.GetFocusedElement() is Control trigger)
        {
            _navigationReturnFocus = (trigger, Views.ModalInitialFocus.ReturnMethod(trigger));
        }

        ApplyShellInteractionState(ShellInteractionHost, _isStartupShellEnabled && !_isStartupInputLoading, viewModel);
        if (_navigationReturnFocus is not { } focus) { return; }
        Dispatcher.UIThread.Post(() =>
        {
            if (!ShellInteractionHost.IsEnabled) { return; }
            _navigationReturnFocus = null;
            _ = focus.Target.Focus(focus.Method);
        }, DispatcherPriority.Input);
    }

    internal static void ApplyShellInteractionState(
        Control shellInteractionHost,
        bool isStartupShellEnabled,
        MainWindowViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(shellInteractionHost);
        ArgumentNullException.ThrowIfNull(viewModel);
        bool interactive = isStartupShellEnabled && !viewModel.Merge.IsAbDummyDpPromptOpen &&
            !viewModel.IsSettingsModalOpen && !viewModel.Navigation.IsNavigationClearConfirmationOpen &&
            !viewModel.OutputDelivery.IsOpen;
        shellInteractionHost.IsEnabled = interactive;
        shellInteractionHost.IsHitTestVisible = interactive;
    }

    private void CaptureOutputDeliveryReturnFocus(
        MainWindowViewModel viewModel,
        object? triggeringControl, NavigationMethod returnMethod)
    {
        if (triggeringControl is not IInputElement returnFocus)
        {
            return;
        }

        Dispatcher.UIThread.Post(
            () => OutputDeliveryModal?.CaptureReturnFocus(
                returnFocus, returnMethod, () => viewModel.CanRestoreOutputDeliveryFocus),
            DispatcherPriority.Input);
    }

    private Views.OutputDeliveryConfirmationModal? OutputDeliveryModal =>
        OutputDeliveryConfirmationModalHost.GetVisualDescendants()
            .OfType<Views.OutputDeliveryConfirmationModal>().FirstOrDefault();

    private void Reports_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not ReportPresentationViewModel reports)
        {
            return;
        }

        if (e.PropertyName == nameof(ReportPresentationViewModel.ReportHistoryCount))
        {
            if (_localStateSealed)
            {
                _historyChangedWhileSealed = true;
            }
            else if (!_isDisposed)
            {
                LaunchCoordinator.Persistence.QueueLocalState(() => _reportHistoryPersistence.Queue(reports.ExportReportHistory()));
            }
        }

        if (e.PropertyName != nameof(ReportPresentationViewModel.HasReportToast))
        {
            return;
        }

        if (reports.HasReportToast)
        {
            _reportToastFadeTimer.Stop();
            _reportToastHoldTimer.Stop();
            reports.SetReportToastOpacity(1);
            _reportToastHoldTimer.Start();
        }
        else
        {
            _reportToastHoldTimer.Stop();
            _reportToastFadeTimer.Stop();
            ReportToastLayer.ZIndex = 0;
        }
    }

    internal void ReportUiEventFailure(string operation, Exception failure)
    {
        (DataContext as MainWindowViewModel)?.ReportUiEventFailure(operation, failure);
    }

    // Settings is declared above the toast layer, and a failure must not hide behind it.
    private void ViewModel_OnUiEventFailureReported(object? sender, EventArgs e)
    {
        ReportToastLayer.ZIndex = 1;
    }

    private bool IsReportHistoryGenerationCurrent(long generation)
    {
        return _reportHistoryPersistence.IsCurrentGeneration(generation);
    }

    private bool IsShellPreferenceGenerationCurrent(long generation)
    {
        return _shellPreferencePersistence.IsCurrentGeneration(generation);
    }

    private void PostLocalStateSaveOutcome(
        LocalStateSaveTarget target,
        Exception? failure,
        long generation,
        Func<long, bool> isCurrentGeneration)
    {
        // Saves finish on the thread pool; the notice is UI-thread state and ignores outcomes once detached. A
        // newer snapshot for this target can also be queued after the coordinator reported this generation as
        // latest but before this post is drained here, so re-check freshness now and discard a stale outcome
        // instead of letting it clear the notice while that newer snapshot is still unsaved.
        Dispatcher.UIThread.Post(() =>
        {
            if (isCurrentGeneration(generation))
            {
                _localStateSave.ObserveSave(target, failure);
            }
        });
    }

    private static bool IsShellPreferenceProperty(string? propertyName)
    {
        return propertyName is
            nameof(MainWindowViewModel.SelectedTheme) or
            nameof(MainWindowViewModel.SelectedLanguage) or
            nameof(MainWindowViewModel.IsReducedMotionEnabled) or
            nameof(MainWindowViewModel.ExpandInputDetailsByDefault);
    }

    private void ApplyDeferredShellContent(MainWindowViewModel viewModel)
    {
        PageHost.EnsureContent(DeviceContextHost, viewModel.IsDeviceContextVisible, viewModel);
        PageHost.EnsureContent(HomePageHost, viewModel.IsHomeVisible, viewModel);
        PageHost.EnsureContent(HexEditorPageHost, viewModel.IsHexEditorVisible, viewModel);
        PageHost.EnsureContent(ReplacePageHost, viewModel.IsReplaceVisible, viewModel.Replace);
        PageHost.EnsureContent(MergePageHost, viewModel.IsMergeVisible, viewModel.Merge);
        PageHost.EnsureContent(ReportToastHost, viewModel.Reports.HasReportToast, viewModel.Reports);

        PageHost.EnsureContent(SettingsModalHost, viewModel.IsSettingsModalOpen, viewModel);
        PageHost.EnsureContent(OutputDeliveryConfirmationModalHost, viewModel.OutputDelivery.IsOpen, viewModel.OutputDelivery);
        PageHost.EnsureContent(ReplaceSelectionModalHost, viewModel.Replace.IsReplaceSelectionModalOpen, viewModel.Replace);
        PageHost.EnsureContent(WorkflowContextSetupModalHost, viewModel.WorkflowSession.IsWorkflowContextModalOpen, viewModel.WorkflowSession);
        PageHost.EnsureContent(NavigationClearConfirmationModalHost, viewModel.Navigation.IsNavigationClearConfirmationOpen, viewModel.Navigation);
        PageHost.EnsureContent(AbSameTpConflictModalHost, viewModel.Merge.IsAbSameTpConflictPromptOpen, viewModel.Merge);
        PageHost.EnsureContent(AbDummyDpConfirmationModalHost, viewModel.Merge.IsAbDummyDpPromptOpen, viewModel.Merge);
        PageHost.EnsureContent(MessageCenterModalHost, viewModel.MessageCenter.IsOpen, viewModel.MessageCenter);
        PageHost.EnsureContent(ReportModalHost, viewModel.Reports.IsReportModalOpen, viewModel.Reports);
    }

    private void ApplyThemePreference(string selectedTheme)
    {
        RequestedThemeVariant = selectedTheme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    private void RefreshPreloadPresentation(MainWindowViewModel viewModel)
    {
        _preloadLoading.SetReducedMotion(viewModel.IsReducedMotionEnabled);
        _preloadSession.SetReducedMotion(viewModel.IsReducedMotionEnabled);
        _preloadSession.Relocalize(viewModel.Text);
        ApplyPreloadStage(
            _preloadSession,
            _preloadLoading,
            viewModel.Text,
            _preloadSession.CatalogStage);
    }

}
