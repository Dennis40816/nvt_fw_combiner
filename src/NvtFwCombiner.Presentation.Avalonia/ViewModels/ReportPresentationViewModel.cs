using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum ReportPublicationOutcome { Unknown, Published, Superseded, Failed }

internal readonly record struct ReportPublicationResult(
    ReportPublicationOutcome Outcome,
    string Diagnostic = "");

internal sealed partial class ReportPresentationViewModel : ObservableObject
{
    internal WindowPublicationLease? WindowPublication { get; set; }
    internal CapturePersistenceScope Persistence { get; set; } = new(false);
    private readonly Lock _saveOperationLock = new();
    private int _saveOperationsInFlight;
    private TaskCompletionSource _saveOperationsIdle = CompletedSaveIdleSignal();

    internal Task WhenSavesIdleAsync()
    {
        lock (_saveOperationLock)
        {
            return _saveOperationsIdle.Task;
        }
    }

    internal IDisposable BeginSaveOperation()
    {
        lock (_saveOperationLock)
        {
            if (_saveOperationsInFlight++ == 0)
            {
                _saveOperationsIdle = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
        return new SaveOperationRegistration(this);
    }

    private static TaskCompletionSource CompletedSaveIdleSignal()
    {
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        idle.SetResult();
        return idle;
    }

    private sealed class SaveOperationRegistration(ReportPresentationViewModel owner) : IDisposable
    {
        private ReportPresentationViewModel? _owner = owner;

        public void Dispose()
        {
            ReportPresentationViewModel? owner = Interlocked.Exchange(ref _owner, null);
            if (owner is null)
            {
                return;
            }
            lock (owner._saveOperationLock)
            {
                if (--owner._saveOperationsInFlight == 0)
                {
                    _ = owner._saveOperationsIdle.TrySetResult();
                }
            }
        }
    }

    internal async Task NotifyReportSavedWhenAllowedAsync(string destinationName, bool bestEffortProviderWrite = false)
    {
        if (WindowPublication is null ||
            await WindowPublication.WaitToPublishAsync(static () => true, CancellationToken.None))
        {
            NotifyReportSaved(destinationName, bestEffortProviderWrite);
        }
    }

    internal async Task NotifyReportSaveFailedWhenAllowedAsync(string? destinationName, Exception failure)
    {
        if (WindowPublication is null ||
            await WindowPublication.WaitToPublishAsync(static () => true, CancellationToken.None))
        {
            NotifyReportSaveFailed(destinationName, failure);
        }
    }

    private static readonly JsonSerializerOptions RunErrorReportJsonOptions = new() { WriteIndented = true };
    private readonly Action _beforeOpen;
    private readonly Func<ShellTextResources> _textProvider;
    private readonly AsyncRelayCommand _relocalizeLoadedReportCommand;
    private CancellationTokenSource? _reportRelocalizationIterationCancellation;
    private long _reportRelocalizationRequestVersion;
    private long _reportProjectionGeneration;

    internal ILocalFileStore? LocalFiles { get; set; }

    internal bool IsOtherModalOpen
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                ClearReportHistoryCommand.NotifyCanExecuteChanged();
            }
        }
    }

    internal ReportPresentationViewModel(
        Func<ShellTextResources> textProvider,
        Action beforeOpen)
    {
        ArgumentNullException.ThrowIfNull(textProvider);
        ArgumentNullException.ThrowIfNull(beforeOpen);
        _textProvider = textProvider;
        _beforeOpen = beforeOpen;
        _relocalizeLoadedReportCommand = new AsyncRelayCommand(RelocalizeLoadedReportAsync);
        ShowReportCommand = new RelayCommand(ShowReport, () => CanOpenReport);
        CloseReportCommand = new RelayCommand(CloseReport);
        DismissReportToastCommand = new RelayCommand(DismissReportToast);
        ShowReportHistoryCommand = new RelayCommand(ShowReportHistory, () => CanOpenReportHistory);
        CloseReportHistoryCommand = new RelayCommand(CloseReportHistory);
        ClearReportHistoryCommand = new RelayCommand(RequestClearReportHistory, () => CanClearReportHistory && !IsOtherModalOpen);
        OpenReportHistoryEntryAsyncCommand = new AsyncRelayCommand<ReportHistoryEntryViewModel>(OpenReportHistoryEntryAsync);
        RemoveReportHistoryEntryCommand = new RelayCommand<ReportHistoryEntryViewModel>(RemoveReportHistoryEntry);
    }

    public ShellTextResources Text => _textProvider();

    internal bool IsRelocalizationRunning => _relocalizeLoadedReportCommand.IsRunning;

    internal Task? RelocalizationTask => _relocalizeLoadedReportCommand.ExecutionTask;

    public ReportReviewViewModel LoadedReport { get; private set; } = ReportReviewViewModel.Empty;

    public string LoadedReportJson { get; private set; } = string.Empty;

    public bool HasLoadedReport => !LoadedReport.IsEmpty;

    internal string? SelectedReportFileName { get; private set; }

    public bool CanOpenReport => HasLoadedReport;

    public string ReportActionLabel => Text.GetReportActionLabel(HasLoadedReport);

    public string ReportActionStatus => HasLoadedReport
        ? LoadedReport.Status
        : Text.GetReportActionStatus(hasLoadedReport: false, LoadedReport.Status);

    public bool IsReportModalOpen { get; private set; }

    public bool HasReportToast { get; private set; }

    public double ReportToastOpacity { get; private set; }

    public string ReportToastText { get; private set; } = string.Empty;

    public string ShellToastTitle { get; private set; } = string.Empty;

    public string? ReportLoadFailureReason { get; private set; }
    private string? _reportLoadFailureSource;
    private string _reportLoadFailureKey = "ReportLoadFailedToast";
    public string ReportLoadFailureText => _reportLoadFailureKey == "ReportLoadFailedToast"
        ? Text.ReportLoadFailedToast : Text.Format(_reportLoadFailureKey, _reportLoadFailureSource);

    public bool HasReportLoadFailure => ReportLoadFailureReason is not null;

    /// <summary>The raw exception text of a failed save, shown only in the toast tooltip.</summary>
    public string? ReportToastDiagnostic { get; private set; }

    public ToastModel ReportToast => new(ShellToastTitle, ReportToastText, null, ReportToastDiagnostic);

    public string ReportSaveFileName => HasLoadedReport
        ? $"{SanitizeFileName(LoadedReport.Title)}.json"
        : "nvt-fw-combiner-report.json";

    public IRelayCommand ShowReportCommand { get; }

    public IRelayCommand CloseReportCommand { get; }

    public IRelayCommand DismissReportToastCommand { get; }

    /// <summary>Loads a CLI/application run report JSON into the readable report modal.</summary>
    public void LoadReportJson(string json, string sourceName)
    {
        SelectedReportFileName = Path.GetFileName(sourceName);
        long generation = BeginReportProjection();
        ReportReviewViewModel report;
        try
        {
            report = ReportReviewViewModel.FromJson(json, sourceName, language: Text.Language);
        }
        catch (Exception exception) when (IsReportMaterializationException(exception))
        {
            report = ReportReviewViewModel.Error(sourceName, exception.Message, language: Text.Language);
        }

        if (IsCurrentReportProjection(generation))
        {
            ApplyLoadedReport(report, json, sourceName);
        }
    }

    /// <summary>Loads one admitted report-file snapshot unless a newer report wins.</summary>
    internal async Task<ReportPublicationResult> LoadReportFileAsync(
        Func<CancellationToken, ValueTask<string>> readFile,
        string sourceName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(readFile);
        ArgumentNullException.ThrowIfNull(sourceName);
        SelectedReportFileName = Path.GetFileName(sourceName);
        long generation = BeginReportProjection();
        string json;
        ReportReviewViewModel report;
        try
        {
            json = await readFile(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentReportProjection(generation))
            {
                return new(ReportPublicationOutcome.Superseded);
            }

            report = await ProjectReportAsync(
                json,
                sourceName,
                outputArtifactPath: null,
                cancellationToken,
                materializationErrorsAsReport: false);
        }
        catch (Exception exception) when (
            exception is LocalFileReadException || IsReportMaterializationException(exception))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentReportProjection(generation))
            {
                return new(ReportPublicationOutcome.Superseded);
            }

            NotifyReportLoadFailed(exception.Message, sourceName);
            return new(ReportPublicationOutcome.Failed, exception.Message);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!IsCurrentReportProjection(generation))
        {
            return new(ReportPublicationOutcome.Superseded);
        }

        ApplyLoadedReport(report, json, sourceName);

        return new(ReportPublicationOutcome.Published);
    }

    internal Task<ReportReviewViewModel> ProjectReportAsync(
        string json,
        string sourceName,
        string? outputArtifactPath,
        CancellationToken cancellationToken,
        bool materializationErrorsAsReport = true)
    {
        return ProjectReportAsync(language =>
        {
            try
            {
                return ReportReviewViewModel.FromJsonCancellable(
                    json, sourceName, outputArtifactPath, language, cancellationToken);
            }
            catch (Exception exception) when (materializationErrorsAsReport && IsReportMaterializationException(exception))
            {
                return ReportReviewViewModel.Error(sourceName, exception.Message, language: language);
            }
        }, cancellationToken);
    }

    private async Task<T> ProjectReportAsync<T>(Func<ShellLanguage, T> project, CancellationToken cancellationToken)
    {
        ShellLanguage language;
        T result;
        do
        {
            language = Text.Language;
            result = await Task.Run(() => project(language), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
        while (language != Text.Language);
        return result;
    }

    internal async Task<ReportReviewViewModel> ProjectReportAsync(
        CompositionRunReport report,
        bool suppressOutput,
        string sourceName,
        string? outputArtifactPath,
        CancellationToken cancellationToken,
        bool materializationErrorsAsReport = true,
        CompositionRunInspectionSnapshot? inspectionSnapshot = null)
    {
        ArgumentNullException.ThrowIfNull(report);

        return await ProjectReportAsync(language =>
        {
            try
            {
                return ReportReviewViewModel.FromReportCancellable(
                    report,
                    suppressOutput,
                    sourceName,
                    outputArtifactPath,
                    inspectionSnapshot,
                    language,
                    cancellationToken);
            }
            catch (Exception exception) when (
                materializationErrorsAsReport && IsReportMaterializationException(exception))
            {
                return ReportReviewViewModel.Error(sourceName, exception.Message, language: language);
            }
        }, cancellationToken);
    }

    internal long BeginReportProjection(bool preserveHistoryReopen = false)
    {
        if (!preserveHistoryReopen && OpenReportHistoryEntryAsyncCommand is { IsRunning: true } historyReopen)
        {
            historyReopen.Cancel();
        }

        CancelReportRelocalization();

        return Interlocked.Increment(ref _reportProjectionGeneration);
    }

    internal bool IsCurrentReportProjection(long generation)
    {
        return Volatile.Read(ref _reportProjectionGeneration) == generation;
    }

    private void ApplyLoadedReport(
        ReportReviewViewModel report,
        string json,
        string sourceName)
    {
        CancelReportRelocalization();
        LoadedReport = report;
        LoadedReportJson = json;
        CaptureLoadedReportInHistory();
        SetReportToast(Text.FormatReportLoadedToast(sourceName));
        NotifyReportChanged();
    }

    public void LoadReportError(string sourceName, string message, string issueTitle = "report-load")
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        ArgumentNullException.ThrowIfNull(message);

        ReportReviewViewModel report = ReportReviewViewModel.Error(sourceName, message, issueTitle, Text.Language);
        LoadReportError(report, issueTitle == "report-load" ? Text.FormatReportIssueToast(sourceName) : report.OutcomeMessage,
            recordInHistory: true);
    }

    private void LoadReportError(ReportReviewViewModel report, string toast, bool recordInHistory)
    {
        _ = BeginReportProjection();
        LoadedReport = report;
        LoadedReportJson = string.Empty;
        if (recordInHistory)
        {
            CaptureLoadedReportInHistory();
        }

        // An unrecorded error follows a history load, so that load's own failure stays listed.
        SetShellToast(Text.ReportToastTitle, toast, recordInHistory ? null : ReportLoadFailureReason);
        NotifyReportChanged();
    }

    /// <summary>Shows a compact notification after the report is written to disk.</summary>
    public void NotifyReportSaved(string destinationName, bool bestEffortProviderWrite = false)
    {
        SetReportToast(Text.FormatReportSavedToast(destinationName, bestEffortProviderWrite));
    }

    /// <summary>Keeps the original load failure in report-list details without replacing the current report.</summary>
    internal void NotifyReportLoadFailed(string reason, string? sourceName = null, bool fromHistory = false)
    {
        _reportLoadFailureSource = sourceName;
        _reportLoadFailureKey = fromHistory ? "ReportHistoryOpenFailed"
            : string.IsNullOrWhiteSpace(sourceName) ? "ReportLoadFailedToast" : "ReportLoadFailedSourceToast";
        SetShellToast(Text.ReportToastTitle, ReportLoadFailureText, reason, reason);
    }

    /// <summary>Shows why the startup inputs were not applied without replacing a newer report.</summary>
    internal void NotifyStartupInputFailed(
        string reason, bool historyLoaded, (string Ic, string? Number, string Choices)? unavailable)
    {
        ReportReviewViewModel report = ReportReviewViewModel.Error(
            Text.Get("ReportStartupArguments"), reason, "input-startup", Text.Language, unavailable);
        if (historyLoaded)
        {
            LoadReportError(report, report.OutcomeMessage, recordInHistory: false);
            return;
        }

        _reportLoadFailureSource = null;
        _reportLoadFailureKey = "ReportStartupInputFailed";
        SetShellToast(Text.ReportToastTitle, report.OutcomeMessage, reason, reason);
    }

    /// <summary>Reports a failed save without replacing the loaded report or its history.</summary>
    public void NotifyReportSaveFailed(string? destinationName = null, Exception? failure = null)
    {
        string message = failure is ProtectedFileOverwriteException
            ? Text.Format("ReportSaveProtectedDestinationToast", destinationName) : Text.FormatReportSaveFailedToast(destinationName);
        SetShellToast(Text.ReportToastTitle, message, reportLoadFailureReason: null, failure?.Message);
    }

    public void LoadRunErrorReport(
        string action,
        string profileId,
        string icId,
        string number,
        string message,
        IReadOnlyDictionary<string, string> slotPaths,
        string compositionKind = "Merge",
        string modeId = ExperienceIds.StandardMerge,
        string experienceId = ExperienceIds.StandardMerge,
        string issueCode = CompositionPlanningIssueCodes.UiRunFailed,
        string? rulePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentNullException.ThrowIfNull(profileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentNullException.ThrowIfNull(number);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(slotPaths);
        ArgumentException.ThrowIfNullOrWhiteSpace(issueCode);

        _ = BeginReportProjection();
        DateTimeOffset timestamp = DateTimeOffset.UtcNow;
        var report = new
        {
            RunId = $"ui-{action.ToLowerInvariant()}-error-{timestamp.ToUnixTimeMilliseconds()}",
            ProfileId = string.IsNullOrWhiteSpace(profileId) ? ExperienceIds.StandardMerge : profileId,
            ProfileVersion = string.Empty,
            IcId = icId,
            ModeId = modeId,
            ExperienceId = experienceId,
            CompositionKind = compositionKind,
            StartedAtUtc = timestamp,
            CompletedAtUtc = timestamp,
            Inputs = slotPaths
                .OrderBy(path => path.Key, StringComparer.Ordinal)
                .Select(path => new
                {
                    AddressSpaceId = path.Key,
                    BindingId = path.Key,
                    Size = 0,
                    Sha256 = string.Empty,
                    ArtifactId = Path.GetFileName(path.Value),
                    OriginalFileName = Path.GetFileName(path.Value),
                }),
            Operations = Array.Empty<object>(),
            Mutations = Array.Empty<object>(),
            Issues = new[]
            {
                new
                {
                    Code = issueCode,
                    Severity = "error",
                    Message = message,
                    OperationId = string.IsNullOrWhiteSpace(number) ? icId : $"{icId} / {number}",
                },
            },
            Output = new
            {
                FileName = "No output",
                Size = 0,
                Committed = false,
                Sha256 = string.Empty,
            },
        };

        string json = JsonSerializer.Serialize(report, RunErrorReportJsonOptions);
        LoadedReport = ReportReviewViewModel.FromJson(json, Text.Format("ReportRunErrorSource", action), language: Text.Language);
        LoadedReport.ProtectedPaths = [.. slotPaths.Values.Append(rulePath).OfType<string>()];
        LoadedReportJson = json;
        CaptureLoadedReportInHistory();
        SetReportToast(Text.Format("ReportRunFailedToast", action));
        NotifyReportChanged();
    }

    public void SetReportToastOpacity(double opacity)
    {
        double next = Math.Clamp(opacity, 0, 1);
        if (Math.Abs(ReportToastOpacity - next) < 0.001)
        {
            return;
        }

        ReportToastOpacity = next;
        OnPropertyChanged(nameof(ReportToastOpacity));
    }

    internal void ShowReport()
    {
        if (!HasLoadedReport)
        {
            return;
        }

        PrepareReportOpen();
        OpenLoadedReport();
    }

    /// <summary>Runs the fallible steps that precede opening the report review, before any report state changes.</summary>
    private void PrepareReportOpen()
    {
        CancelReportHistoryReopen();
        _beforeOpen();
    }

    /// <summary>Opens the review of the loaded report; it only assigns state and raises isolated notifications.</summary>
    private void OpenLoadedReport()
    {
        SetReportModalOpen(showHistory: false);
        NotifyReportModalOpened();
    }

    private void SetReportModalOpen(bool showHistory)
    {
        IsReportModalOpen = true;
        IsReportHistoryViewOpen = showHistory;
        HasReportToast = false;
        ReportToastOpacity = 0;
    }

    private void NotifyReportModalOpened()
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsReportModalOpen)));
        NotifyReportViewModeChanged();
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReportToast)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportToastOpacity)));
    }

    private void CloseReport()
    {
        CancelReportHistoryDeletion();
        CancelReportHistoryReopen();
        if (!IsReportModalOpen)
        {
            return;
        }

        IsReportModalOpen = false;
        IsReportHistoryViewOpen = false;
        OnPropertyChanged(nameof(IsReportModalOpen));
        NotifyReportViewModeChanged();
    }

    private void DismissReportToast()
    {
        if (!HasReportToast)
        {
            return;
        }

        HasReportToast = false;
        ReportToastOpacity = 0;
        OnPropertyChanged(nameof(HasReportToast));
        OnPropertyChanged(nameof(ReportToastOpacity));
    }

    private void SetReportToast(string text)
    {
        SetShellToast(Text.ReportToastTitle, text);
    }

    // Two overloads: the two-argument one is passed as a method group.
    internal void SetShellToast(string title, string text)
    {
        SetShellToast(title, text, reportLoadFailureReason: null);
    }

    internal void SetShellToast(string title, string text, string? reportLoadFailureReason, string? diagnostic = null)
    {
        ReportToastDiagnostic = diagnostic;
        ReportLoadFailureReason = reportLoadFailureReason;
        ShellToastTitle = title;
        ReportToastText = text;
        HasReportToast = true;
        ReportToastOpacity = 1;
        NotifyShellToastChanged();
    }

    private void NotifyShellToastChanged()
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportLoadFailureReason)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportLoadFailureText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReportLoadFailure)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ShellToastTitle)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportToastText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportToast)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReportToast)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportToastOpacity)));
    }

    private void NotifyReportViewModeChanged()
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsReportHistoryViewOpen)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsReportReviewViewOpen)));
    }

    private void NotifyReportChanged()
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(LoadedReport)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(LoadedReportJson)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasLoadedReport)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(CanOpenReport)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportActionLabel)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportActionStatus)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportSaveFileName)));
        PresentationObserver.Invoke(ShowReportCommand.NotifyCanExecuteChanged);
    }

    internal void ApplyLanguageChanged()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(ReportActionLabel));
        OnPropertyChanged(nameof(ReportActionStatus));
        OnPropertyChanged(nameof(RunReportSummary));
        OnPropertyChanged(nameof(ReportHistoryStorageSummary));
        OnPropertyChanged(nameof(ReportHistoryStorageWarning));
        NotifyHistoryDeletionTextChanged();
        if (HasReportLoadFailure)
        {
            ReportToastText = ReportLoadFailureText;
            NotifyShellToastChanged();
        }
        RequestReportRelocalization();
    }

    private void RequestReportRelocalization()
    {
        _ = Interlocked.Increment(ref _reportRelocalizationRequestVersion);
        Volatile.Read(ref _reportRelocalizationIterationCancellation)?.Cancel();
        if (!_relocalizeLoadedReportCommand.IsRunning)
        {
            _relocalizeLoadedReportCommand.Execute(null);
        }
    }

    private void CancelReportRelocalization()
    {
        Volatile.Read(ref _reportRelocalizationIterationCancellation)?.Cancel();
    }

    /// <summary>
    /// Publishes a generated report completely or not at all. Every fallible step, including the pre-open hook,
    /// completes before the first report state change or notification, and the commit that follows only assigns
    /// state and raises isolated notifications, so a failed publication rethrows without any observer having seen
    /// the report and never leaves it behind a result that says it is unavailable.
    /// </summary>
    internal void PublishGeneratedReport(
        ReportReviewViewModel report,
        string reportJson,
        string action,
        bool show)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(reportJson);
        ArgumentNullException.ThrowIfNull(action);
        ShellTextResources text = Text;
        string toastTitle = text.ReportToastTitle;
        string toastText = report.IsPartialDelivery ? report.OutcomeMessage : report.HasKnownBlockingOutcome
            ? text.Format("ReportRunFailedToast", action) : text.FormatReportGeneratedToast(action);
        bool open = show && !report.IsEmpty;
        if (open)
        {
            PrepareReportOpen();
        }

        // The pre-open hook may itself publish a report, so the entry takes its sequence only after the hook.
        ReportHistoryEntryViewModel? historyEntry = report.IsEmpty ? null : CreateReportHistoryEntry(report, reportJson);

        // Commit: nothing below can fail, because PresentationObserver isolates every notification sink.
        LoadedReport = report;
        LoadedReportJson = reportJson;
        if (historyEntry is not null)
        {
            AddReportHistoryEntry(historyEntry);
        }

        SetShellToast(toastTitle, toastText);
        NotifyReportChanged();
        if (open)
        {
            OpenLoadedReport();
        }
    }

    private static string SanitizeFileName(string title)
    {
        string candidate = string.IsNullOrWhiteSpace(title)
            ? "nvt-fw-combiner-report"
            : title.Trim();
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            candidate = candidate.Replace(invalid, '-');
        }

        return candidate.Length == 0 ? "nvt-fw-combiner-report" : candidate;
    }

    /// <summary>The single classification of failures that leave a report unmaterialized.</summary>
    internal static bool IsReportMaterializationException(Exception exception)
    {
        return exception is JsonException or
            InvalidOperationException or
            ArgumentException or
            FormatException or
            OverflowException;
    }
}
