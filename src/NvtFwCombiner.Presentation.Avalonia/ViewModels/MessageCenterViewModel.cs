using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MessageCenterViewModel : ObservableObject
{
    private readonly Func<ShellTextResources> _textProvider;
    private readonly ISystemInformationService _systemInformation;
    private readonly IExternalProcessorEnvironmentLoader _externalEnvironment;
    private readonly ISystemDiagnosticsExporter _exporter;
    private readonly Action<bool> _diagnosticsChanged;
    private readonly Func<CancellationToken, Task>? _externalEnvironmentChanged;
    private readonly ExternalEnvironmentPublication _environmentPublication = new();
    private Task? _activeRefresh;
    private bool _activeRefreshReloadsCatalog;
    private string? _exportFailureFileName;
    private string ExportFailureText => _exportFailureFileName is { } file
        ? Text.Format("DiagnosticsExportFailedDestinationLabel", file) : Text.DiagnosticsExportFailedLabel;

    internal MessageCenterViewModel(
        Func<ShellTextResources> textProvider,
        ISystemInformationService systemInformation,
        IExternalProcessorEnvironmentLoader externalEnvironment,
        ISystemDiagnosticsExporter exporter,
        ReportPresentationViewModel reports,
        Action<bool> diagnosticsChanged,
        Func<CancellationToken, Task>? externalEnvironmentChanged = null)
    {
        _textProvider = textProvider ?? throw new ArgumentNullException(nameof(textProvider));
        _systemInformation = systemInformation ?? throw new ArgumentNullException(nameof(systemInformation));
        _externalEnvironment = externalEnvironment ?? throw new ArgumentNullException(nameof(externalEnvironment));
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
        Reports = reports ?? throw new ArgumentNullException(nameof(reports));
        _diagnosticsChanged = diagnosticsChanged ?? throw new ArgumentNullException(nameof(diagnosticsChanged));
        _externalEnvironmentChanged = externalEnvironmentChanged;
        OpenCommand = new RelayCommand(Open);
        CloseCommand = new RelayCommand(Close);
        OpenRunReportsCommand = new RelayCommand(() =>
        {
            Reports.CloseReportCommand.Execute(null);
            SelectSystemInformation(false);
            Open();
        });
        ShowRunReportsCommand = new RelayCommand(() => SelectSystemInformation(false));
        ShowSystemInformationCommand = new RelayCommand(() => SelectSystemInformation(true));
        ShowImportantActivityCommand = new RelayCommand(() => SelectedActivityFilter = SystemActivityFilter.Important);
        ShowWarningActivityCommand = new RelayCommand(() => SelectedActivityFilter = SystemActivityFilter.Warnings);
        ShowErrorActivityCommand = new RelayCommand(() => SelectedActivityFilter = SystemActivityFilter.Errors);
        ToggleDebugActivityCommand = new RelayCommand(() => IsDebugActivityExpanded = !IsDebugActivityExpanded);
        RefreshCommand = new AsyncRelayCommand(
            RefreshExplicitAsync);
        NotifyActivityChanged();
    }

    public ShellTextResources Text => _textProvider();

    internal long ExportContextGeneration { get; private set; }

    internal bool IsExportContextCurrent(long generation)
    {
        return generation == ExportContextGeneration && IsOpen && IsSystemInformationSelected;
    }

    public IRelayCommand OpenRunReportsCommand { get; }

    /// <summary>Latest immutable System Information observation.</summary>
    public SystemInformationSnapshot Current => _systemInformation.Current;

    /// <summary>Existing persisted run-report owner, referenced without merging its lifecycle.</summary>
    public ReportPresentationViewModel Reports { get; }

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunReportsSelected))]
    public partial bool IsSystemInformationSelected { get; private set; } = true;

    /// <summary>True when immutable run history is selected.</summary>
    public bool IsRunReportsSelected => !IsSystemInformationSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImportantActivitySelected))]
    [NotifyPropertyChangedFor(nameof(IsWarningActivitySelected))]
    [NotifyPropertyChangedFor(nameof(IsExportStatusVisible))]
    [NotifyPropertyChangedFor(nameof(IsErrorActivitySelected))]
    public partial SystemActivityFilter SelectedActivityFilter { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DebugActivityActionLabel))]
    public partial bool IsDebugActivityExpanded { get; set; }

    partial void OnSelectedActivityFilterChanged(SystemActivityFilter value)
    {
        NotifyActivityChanged();
    }

    partial void OnIsDebugActivityExpandedChanged(bool value)
    {
        NotifyActivityChanged();
    }

    public bool IsImportantActivitySelected => SelectedActivityFilter == SystemActivityFilter.Important;

    public bool IsWarningActivitySelected => SelectedActivityFilter == SystemActivityFilter.Warnings;

    public bool IsErrorActivitySelected => SelectedActivityFilter == SystemActivityFilter.Errors;

    public string DebugActivityActionLabel => IsDebugActivityExpanded
        ? Text.HideDebugActivityLabel
        : Text.ShowDebugActivityLabel;

    public string SessionActivitySummary => IsDebugActivityExpanded
        ? Text.FormatSessionActivitySummary(_systemInformation.Activity.Count)
        : string.Empty;

    public IReadOnlyList<MessageCenterActivityItem> ActivityItems { get; private set; } = [];

    public bool HasActivityItems => ActivityItems.Count > 0;

    public bool HasNoActivityItems => !HasActivityItems;

    public int ActiveBadgeCount => Current.ActiveDiagnostics.Count;

    public bool HasActiveDiagnostics => ActiveBadgeCount > 0;

    public bool HasNoActiveDiagnostics => !HasActiveDiagnostics;

    /// <summary>Localized diagnostic projections; stable codes remain Application-owned.</summary>
    public IReadOnlyList<MessageCenterDiagnosticItem> ActiveDiagnostics { get; private set; } = [];

    public ActionableSystemDiagnostic? GlobalBuildBlocker => Current.ActiveDiagnostics
        .FirstOrDefault(static diagnostic =>
            diagnostic.Severity == SystemDiagnosticSeverity.Blocking);

    public bool IsGlobalBuildBlocked => IsRefreshInProgress || GlobalBuildBlocker is not null;

    public string GlobalBuildBlockerText => IsRefreshInProgress
        ? Text.Get("BuildPausedDuringRefresh")
        : GlobalBuildBlocker is { } blocker
            ? $"{(Text.FindSystemDiagnosticMessage(blocker, forBuildStatus: true) ?? blocker.Message)} {ShellTextResources.GetSystemDiagnosticAction(blocker)}".TrimEnd()
            : string.Empty;

    /// <summary>Compact external-tool publication state, work inventory, and generation.</summary>
    public string ExternalEnvironmentSummary =>
        Text.FormatExternalEnvironmentSummary(_externalEnvironment.Current);

    public string MessageCenterAccessibleName =>
        Text.FormatMessageCenterAccessibleName(ActiveBadgeCount);

    /// <summary>Live system-state announcement after refresh or resolution.</summary>
    public string SystemStatusAnnouncement => IsRefreshInProgress
        ? Text.RefreshingDiagnosticsLabel
        : Text.FormatSystemDiagnosticAnnouncement(ActiveBadgeCount);

    /// <summary>Refresh tooltip and accessible name, also shown as text when motion is reduced.</summary>
    public string RefreshActionLabel => IsRefreshInProgress
        ? Text.RefreshingDiagnosticsLabel
        : Text.RefreshDiagnosticsLabel;

    /// <summary>True while the explicit system refresh is running off the UI thread.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGlobalBuildBlocked))]
    [NotifyPropertyChangedFor(nameof(GlobalBuildBlockerText))]
    [NotifyPropertyChangedFor(nameof(SystemStatusAnnouncement))]
    [NotifyPropertyChangedFor(nameof(RefreshActionLabel))]
    public partial bool IsRefreshInProgress { get; private set; }

    /// <summary>Current export result; never represented as a Build Report.</summary>
    [ObservableProperty]
    public partial string ExportStatus { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExportStatusVisible))]
    public partial bool HasExportFailure { get; private set; }

    public bool IsExportStatusVisible => !HasExportFailure || SelectedActivityFilter == SystemActivityFilter.Warnings;

    public IRelayCommand OpenCommand { get; }

    public IRelayCommand CloseCommand { get; }

    /// <summary>Selects immutable run reports/history.</summary>
    public IRelayCommand ShowRunReportsCommand { get; }

    public IRelayCommand ShowSystemInformationCommand { get; }

    public IRelayCommand ShowImportantActivityCommand { get; }

    public IRelayCommand ShowWarningActivityCommand { get; }

    public IRelayCommand ShowErrorActivityCommand { get; }

    public IRelayCommand ToggleDebugActivityCommand { get; }

    public IAsyncRelayCommand RefreshCommand { get; }

    /// <summary>Refreshes after the background startup catalog warm-up.</summary>
    public Task RefreshAfterStartupAsync(CancellationToken cancellationToken)
    {
        return RefreshAsync(reloadCatalog: false, cancellationToken);
    }

    internal async Task RefreshExternalEnvironmentAfterStartupAsync(
            Action<long, long> progress,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        TaskCompletionSource<ExternalProcessorEnvironmentLoadResult> publication =
            _environmentPublication.Begin();
        try
        {
            ExternalProcessorEnvironmentLoadResult result =
                await _externalEnvironment.LoadToCompletionAsync(progress, cancellationToken);
            switch (result.Outcome)
            {
                case ExternalProcessorEnvironmentLoadOutcome.Succeeded:
                    await RefreshAsync(reloadCatalog: false, cancellationToken);
                    if (_externalEnvironmentChanged is not null)
                    {
                        await _externalEnvironmentChanged(cancellationToken);
                    }
                    _ = publication.TrySetResult(result);
                    return;
                case ExternalProcessorEnvironmentLoadOutcome.Superseded:
                    _ = publication.TrySetResult(result);
                    throw new ShellPreloadSupersededException();
                case ExternalProcessorEnvironmentLoadOutcome.Failed:
                    await RefreshAsync(reloadCatalog: false, cancellationToken);
                    _ = publication.TrySetResult(result);
                    throw new InvalidOperationException(ExternalEnvironmentPublication.Project(result).ErrorMessage);
                case ExternalProcessorEnvironmentLoadOutcome.Unknown:
                default:
                    throw new InvalidOperationException(
                        "External environment loading returned an invalid terminal result.");
            }
        }
        catch (OperationCanceledException exception)
        {
            _ = publication.TrySetCanceled(exception.CancellationToken);
            throw;
        }
        catch (Exception exception)
        {
            _ = publication.TrySetException(exception);
            throw;
        }
    }

    internal async Task<(bool Succeeded, string ErrorMessage)>
        ReloadExternalEnvironmentAfterConfigurationAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource<ExternalProcessorEnvironmentLoadResult> publication =
            _environmentPublication.Begin();
        try
        {
            PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ExternalEnvironmentSummary)));
            ExternalProcessorEnvironmentLoadResult result =
                await _externalEnvironment.LoadToCompletionAsync(progress: null, cancellationToken);
            PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ExternalEnvironmentSummary)));
            (bool succeeded, string errorMessage) resolution = result.Outcome ==
                ExternalProcessorEnvironmentLoadOutcome.Superseded
                    ? await _environmentPublication.AwaitSupersedingAsync(
                        publication.Task,
                        result.RequestGeneration,
                        cancellationToken)
                    : ExternalEnvironmentPublication.Project(result);
            await RefreshDiagnosticsAfterEnvironmentPublicationAsync(cancellationToken);
            _ = publication.TrySetResult(result);
            return resolution;
        }
        catch (OperationCanceledException exception)
        {
            _ = publication.TrySetCanceled(exception.CancellationToken);
            throw;
        }
        catch (Exception exception)
        {
            _ = publication.TrySetException(exception);
            throw;
        }
    }

    public async Task ExportAsync(string destinationPath, CancellationToken cancellationToken)
    {
        long contextGeneration = ExportContextGeneration;
        try
        {
            await _exporter.ExportAsync(
                _systemInformation.CreateBundle(),
                destinationPath,
                cancellationToken);
            if (contextGeneration != ExportContextGeneration) { return; }
            _systemInformation.RecordActivity(new SystemActivityDraft(
                SystemActivityCodes.DiagnosticsExported,
                SystemActivityImportance.Debug,
                SystemActivityCategory.Diagnostics,
                SystemActivitySeverity.Success));
            HasExportFailure = false;
            ExportStatus = Text.DiagnosticsExportedLabel;
            NotifyActivityChanged();
        }
        catch (Exception exception) when (exception is
            IOException or
            UnauthorizedAccessException or
            ArgumentException)
        {
            if (contextGeneration != ExportContextGeneration) { return; }
            ReportExportFailure(destinationPath);
        }
    }

    internal void ReportExportFailure(string? destinationPath = null)
    {
        _exportFailureFileName = destinationPath is null ? null : Path.GetFileName(destinationPath);
        _systemInformation.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.DiagnosticsExportFailed,
            SystemActivityImportance.Important,
            SystemActivityCategory.Diagnostics,
            SystemActivitySeverity.Error, _exportFailureFileName));
        HasExportFailure = true;
        ExportStatus = ExportFailureText;
        NotifyActivityChanged();
    }

    internal void ApplyLanguageChanged()
    {
        NotifyActivityChanged();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(ActiveDiagnostics));
        OnPropertyChanged(nameof(ExternalEnvironmentSummary));
        OnPropertyChanged(nameof(MessageCenterAccessibleName));
        OnPropertyChanged(nameof(SystemStatusAnnouncement));
        OnPropertyChanged(nameof(GlobalBuildBlockerText));
        OnPropertyChanged(nameof(RefreshActionLabel));
        OnPropertyChanged(nameof(DebugActivityActionLabel));
        ExportStatus = HasExportFailure ? ExportFailureText : string.Empty;
    }

    internal void NotifyReportHistoryChanged()
    {
        OnPropertyChanged(nameof(Reports));
    }

    internal void NotifyActivityChanged()
    {
        ActiveDiagnostics =
        [
            .. Current.ActiveDiagnostics.Select(diagnostic => new MessageCenterDiagnosticItem(
                diagnostic.Code, Text.GetSystemDiagnosticCategory(diagnostic.Category),
                diagnostic.Severity,
                Text.GetSystemDiagnosticMessage(diagnostic),
                ShellTextResources.GetSystemDiagnosticAction(diagnostic))),
        ];
        ActivityItems =
        [
            .. Current.ActiveDiagnostics
                .Where(diagnostic => MatchesActivityFilter(SelectedActivityFilter, diagnostic.GetActivitySeverity()))
                .Select(diagnostic => new MessageCenterActivityItem(
                    Current.ObservedAtUtc.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                    Text.GetSystemDiagnosticMessage(diagnostic),
                    ShellTextResources.GetSystemDiagnosticAction(diagnostic),
                    IsDebugActivityExpanded ? Text.GetSystemDiagnosticCategory(diagnostic.Category) : string.Empty,
                    Text.GetSystemActivityStatus(diagnostic.GetActivitySeverity()), diagnostic.GetActivitySeverity(),
                    $"{diagnostic.Code}: {diagnostic.Message}\n{diagnostic.Action}")),
            .. _systemInformation.Activity
                .Where(activity => IsDebugActivityExpanded ||
                    (activity.Importance == SystemActivityImportance.Important &&
                    (activity.Code != SystemActivityCodes.DiagnosticActivated ||
                        !Current.ActiveDiagnostics.Any(diagnostic =>
                            StringComparer.Ordinal.Equals(diagnostic.Code, activity.SubjectId)))))
                .Where(activity => MatchesActivityFilter(SelectedActivityFilter, activity.Severity))
                .OrderByDescending(static activity => activity.Sequence)
                .Select(activity => new MessageCenterActivityItem(
                    activity.ObservedAtUtc.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                    Text.GetSystemActivityTitle(activity, IsDebugActivityExpanded),
                    IsDebugActivityExpanded && activity.Diagnostic is null ? Text.GetSystemActivityDetail(activity) : string.Empty,
                    IsDebugActivityExpanded ? Text.GetSystemActivityCategory(activity.Category) : string.Empty,
                    Text.GetSystemActivityStatus(activity.Severity), activity.Severity,
                    activity.Diagnostic is { } diagnostic
                        ? $"{diagnostic.Code}: {diagnostic.Message}\n{diagnostic.Action}" : string.Empty)),
        ];
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ActivityItems)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasActivityItems)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasNoActivityItems)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(SessionActivitySummary)));
    }

    private static bool MatchesActivityFilter(SystemActivityFilter filter, SystemActivitySeverity severity)
    {
        return filter switch
        {
            SystemActivityFilter.Important => true,
            SystemActivityFilter.Warnings => severity == SystemActivitySeverity.Warning,
            SystemActivityFilter.Errors => severity == SystemActivitySeverity.Error,
            _ => throw new ArgumentOutOfRangeException(nameof(filter)),
        };
    }

    private void Open()
    {
        ExportContextGeneration = checked(ExportContextGeneration + 1);
        HasExportFailure = false;
        ExportStatus = string.Empty;
        NotifyActivityChanged();
        IsOpen = true;
    }

    private void Close()
    {
        ExportContextGeneration = checked(ExportContextGeneration + 1);
        Reports.CloseReportCommand.Execute(null);
        IsOpen = false;
    }

    private void SelectSystemInformation(bool selected)
    {
        if (IsSystemInformationSelected == selected)
        {
            return;
        }

        ExportContextGeneration = checked(ExportContextGeneration + 1);
        IsSystemInformationSelected = selected;
    }

    private Task RefreshAsync(
        bool reloadCatalog,
        CancellationToken cancellationToken)
    {
        if (_activeRefresh is { IsCompleted: false } active)
        {
            return reloadCatalog && !_activeRefreshReloadsCatalog
                ? RefreshAfterActiveAsync(active, reloadCatalog: true, cancellationToken)
                : active.WaitAsync(cancellationToken);
        }

        Task refresh = RefreshCoreAsync(reloadCatalog, cancellationToken);
        _activeRefreshReloadsCatalog = reloadCatalog;
        _activeRefresh = refresh;
        return ObserveRefreshCompletionAsync(refresh);
    }

    private async Task RefreshExplicitAsync(CancellationToken cancellationToken)
    {
        _systemInformation.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.DiagnosticsRefreshRequested,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Diagnostics,
            SystemActivitySeverity.Information));
        NotifyActivityChanged();
        PresentationObserver.Invoke(() => IsRefreshInProgress = true);
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ExternalEnvironmentSummary)));
        TaskCompletionSource<ExternalProcessorEnvironmentLoadResult> publication =
            _environmentPublication.Begin();
        try
        {
            ExternalProcessorEnvironmentLoadResult result =
                await _externalEnvironment.LoadToCompletionAsync(progress: null, cancellationToken);
            PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ExternalEnvironmentSummary)));
            await RefreshAsync(reloadCatalog: true, cancellationToken);
            if (_externalEnvironmentChanged is not null)
            {
                await _externalEnvironmentChanged(cancellationToken);
            }
            _ = publication.TrySetResult(result);
        }
        catch (OperationCanceledException exception)
        {
            _ = publication.TrySetCanceled(exception.CancellationToken);
            throw;
        }
        catch (Exception exception)
        {
            _ = publication.TrySetException(exception);
            throw;
        }
        finally
        {
            PresentationObserver.Invoke(() => IsRefreshInProgress = false);
            PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ExternalEnvironmentSummary)));
        }
    }

    private async Task RefreshCoreAsync(bool reloadCatalog, CancellationToken cancellationToken)
    {
        string? previousPublicationToken = Current.PublicationToken;
        bool publicationChanged = false;
        PresentationObserver.Invoke(() => IsRefreshInProgress = true);
        PresentationObserver.Invoke(() => _diagnosticsChanged(false));
        try
        {
            SystemInformationSnapshot refreshed = await Task.Run(
                () => _systemInformation.Refresh(reloadCatalog, cancellationToken),
                cancellationToken);
            publicationChanged = reloadCatalog && !StringComparer.Ordinal.Equals(
                previousPublicationToken,
                refreshed.PublicationToken);
            PresentationObserver.Invoke(() =>
            {
                HasExportFailure = false;
                ExportStatus = string.Empty;
            });
            NotifySystemStateChanged();
        }
        finally
        {
            PresentationObserver.Invoke(() => IsRefreshInProgress = false);
            if (publicationChanged)
            {
                _diagnosticsChanged(true);
            }
            else
            {
                PresentationObserver.Invoke(() => _diagnosticsChanged(false));
            }
        }
    }

    private async Task RefreshAfterActiveAsync(
        Task active,
        bool reloadCatalog,
        CancellationToken cancellationToken)
    {
        try
        {
            await active.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // The caller still needs a fresh attempt even if the active refresh failed.
        }
        await RefreshAsync(reloadCatalog, cancellationToken);
    }

    private async Task RefreshDiagnosticsAfterEnvironmentPublicationAsync(
        CancellationToken cancellationToken)
    {
        if (_activeRefresh is { IsCompleted: false } active)
        {
            await RefreshAfterActiveAsync(active, reloadCatalog: false, cancellationToken);
            return;
        }

        await RefreshAsync(reloadCatalog: false, cancellationToken);
    }

    private async Task ObserveRefreshCompletionAsync(Task refresh)
    {
        try
        {
            await refresh;
        }
        finally
        {
            if (ReferenceEquals(_activeRefresh, refresh))
            {
                _activeRefresh = null;
            }
        }
    }

    private void NotifySystemStateChanged()
    {
        PresentationObserver.Invoke(NotifyActivityChanged);
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(Current)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ActiveBadgeCount)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasActiveDiagnostics)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasNoActiveDiagnostics)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ActiveDiagnostics)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(GlobalBuildBlocker)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsGlobalBuildBlocked)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(GlobalBuildBlockerText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ExternalEnvironmentSummary)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(MessageCenterAccessibleName)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(SystemStatusAnnouncement)));
    }
}

internal enum SystemActivityFilter
{
    Important,
    Warnings,
    Errors,
}

internal sealed record MessageCenterActivityItem(
    string Time,
    string Title,
    string Detail,
    string Category,
    string Status,
    SystemActivitySeverity Severity,
    string ToolTip)
{
    public bool IsInformation => Severity == SystemActivitySeverity.Information;

    public bool IsSuccess => Severity == SystemActivitySeverity.Success;

    public bool IsWarning => Severity == SystemActivitySeverity.Warning;

    public bool IsError => Severity == SystemActivitySeverity.Error;

    /// <summary>Only the first line of the localized message is emphasized.</summary>
    public string Headline { get; } = Title.Split('\n', 2)[0];

    /// <summary>Keeps the remaining guidance ahead of the source and detail, when present.</summary>
    public string DetailLine
    {
        get
        {
            string context = Category.Length > 0 && Detail.Length > 0 ? $"{Category} · {Detail}" : Category + Detail;
            return $"{Title[Headline.Length..]}\n{context}".Trim('\n');
        }
    }

    /// <summary>Reserves space only when the row has supporting text.</summary>
    public bool HasDetailLine => DetailLine.Length > 0;

    public string AccessibleText => $"{Time}. {Title}. {Category}. {Detail}. {Status}. {ToolTip}";
}

internal sealed record MessageCenterDiagnosticItem(
    string Code,
    string Category,
    SystemDiagnosticSeverity Severity,
    string Message,
    string Action)
{
    public string AccessibleText => $"{Category}. {Message} {Action} {Code}";
}
