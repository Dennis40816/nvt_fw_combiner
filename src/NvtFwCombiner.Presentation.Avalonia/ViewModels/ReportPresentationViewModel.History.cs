using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportPresentationViewModel
{
    internal const int MaxReportHistoryEntries = 12;
    private const int ReportHistoryStorageWarningBytes = 1024 * 1024;
    internal const long MaximumReportHistoryStorageBytes = 16L * 1024 * 1024;
    private int _reportHistorySequence;

    /// <summary>Gets session-local reports that can be reopened without re-running firmware workflows.</summary>
    public ObservableCollection<ReportHistoryEntryViewModel> ReportHistoryEntries { get; } = [];

    public IReadOnlyList<ReportHistoryEntryViewModel> RunReportEntries { get; private set; } = [];

    public bool HasReportHistory => ReportHistoryEntries.Count > 0;

    public bool IsReportHistoryEmpty => !HasReportHistory;

    public int ReportHistoryCount => ReportHistoryEntries.Count;

    public string RunReportSummary => Text.GetRunReportCount(ReportHistoryCount);

    /// <summary>Total in-memory persisted history payload size.</summary>
    public long ReportHistoryTotalBytes => ReportHistoryEntries.Sum(static entry => entry.StoredByteCount);

    public string ReportHistoryStorageSummary => Text.GetReportHistoryStorageSummary(FormatByteCount(ReportHistoryTotalBytes));

    public bool HasReportHistoryStorageWarning => ReportHistoryTotalBytes >= ReportHistoryStorageWarningBytes;

    public string ReportHistoryStorageWarning => Text.GetReportHistoryStorageWarning(
        FormatByteCount(ReportHistoryTotalBytes),
        FormatByteCount(ReportHistoryStorageWarningBytes));

    public bool IsReportHistoryViewOpen { get; private set; }

    public bool IsReportReviewViewOpen => !IsReportHistoryViewOpen;

    public bool CanOpenReportHistory => HasReportHistory;

    public bool CanClearReportHistory => HasReportHistory;

    public IRelayCommand ShowReportHistoryCommand { get; }

    public IRelayCommand CloseReportHistoryCommand { get; }

    public IRelayCommand ClearReportHistoryCommand { get; }

    /// <summary>Cancellable command used by the UI to reopen a report without blocking the dispatcher.</summary>
    public IAsyncRelayCommand<ReportHistoryEntryViewModel> OpenReportHistoryEntryAsyncCommand { get; }

    public IRelayCommand<ReportHistoryEntryViewModel> RemoveReportHistoryEntryCommand { get; }

    /// <summary>Exports persistable report history snapshots, newest first.</summary>
    public IReadOnlyList<ReportHistorySnapshot> ExportReportHistory()
    {
        return [.. ReportHistoryEntries.Where(entry => !string.IsNullOrWhiteSpace(entry.ReportJson))
            .Select(entry => entry.ToSnapshot())];
    }

    /// <summary>Loads and prepares persisted history away from the dispatcher, unless a newer report wins.</summary>
    internal async Task<ReportPublicationResult> LoadReportHistoryAsync(
        Func<CancellationToken, Task<IReadOnlyList<ReportHistorySnapshot>>> loadSnapshots,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loadSnapshots);
        long generation = BeginReportProjection();
        IReadOnlyList<ReportHistorySnapshot> snapshots = await loadSnapshots(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsCurrentReportProjection(generation))
        {
            return new(ReportPublicationOutcome.Superseded);
        }

        PreparedReportHistory prepared = await ProjectReportAsync(
            language => PrepareReportHistory(snapshots, language, cancellationToken), cancellationToken);
        if (!IsCurrentReportProjection(generation))
        {
            return new(ReportPublicationOutcome.Superseded);
        }

        PresentationObserver.Invoke(ReportHistoryEntries.Clear);
        _reportHistorySequence = prepared.Entries.Count;
        foreach (ReportHistoryEntryViewModel entry in prepared.Entries)
        {
            PresentationObserver.Invoke(() => ReportHistoryEntries.Add(entry));
        }
        LoadedReport = prepared.LoadedReport;
        LoadedReportJson = prepared.Entries.Count == 0 ? string.Empty : prepared.Entries[0].ReportJson;
        if (prepared.Failure is { } failure)
        {
            NotifyReportLoadFailed(failure.Reason, failure.Source, fromHistory: true);
        }
        NotifyReportHistoryChanged();
        NotifyReportChanged();
        return new(ReportPublicationOutcome.Published);
    }

    private static PreparedReportHistory PrepareReportHistory(
        IEnumerable<ReportHistorySnapshot> snapshots, ShellLanguage language, CancellationToken cancellationToken)
    {
        var entries = new List<ReportHistoryEntryViewModel>(MaxReportHistoryEntries);
        ReportReviewViewModel? loadedReport = null;
        (string Source, string Reason)? failure = null;
        long retainedBytes = 0;
        foreach (ReportHistorySnapshot snapshot in snapshots.Take(MaxReportHistoryEntries))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReportHistoryEntryViewModel? entry = TryPrepareReportHistoryEntry(
                snapshot, entries.Count + 1, language, reason => failure ??= (snapshot.SourceName, reason),
                cancellationToken, out ReportReviewViewModel? report);
            if (entry is not null && TryRetainHistoryBytes(ref retainedBytes, entry.StoredByteCount))
            {
                entries.Add(entry);
                loadedReport ??= report;
            }
        }
        return new(entries, loadedReport ?? ReportReviewViewModel.Empty, failure);
    }

    private static ReportHistoryEntryViewModel? TryPrepareReportHistoryEntry(
        ReportHistorySnapshot snapshot, int sequence, ShellLanguage language,
        Action<string> reportFailure, CancellationToken cancellationToken, out ReportReviewViewModel? report)
    {
        report = null;
        // Rebuild pre-rename summaries from the original report, including title and context.
        bool hasMetadata = snapshot.Metadata != ReportHistoryMetadataSnapshot.Empty &&
            GeneralMergeIds.ReadPersistedId(snapshot.Metadata.ExperienceId) == snapshot.Metadata.ExperienceId &&
            GeneralMergeIds.ReadPersistedId(snapshot.Metadata.ModeId) == snapshot.Metadata.ModeId;
        if (hasMetadata && sequence > 1)
        {
            try
            {
                using var document = JsonDocument.Parse(snapshot.ReportJson);
                JsonElement root = document.RootElement;
                if (snapshot.Metadata.IssueCount is null)
                {
                    // A v1 row may predate the issue columns. Keep its original metadata for export.
                    (int? Count, bool? Blocking, bool? Warnings) facts;
                    try
                    {
                        facts = ReportReviewViewModel.ReadHistoryIssueFacts(root, language, cancellationToken);
                    }
                    catch (Exception exception) when (IsReportMaterializationException(exception))
                    {
                        reportFailure(exception.Message);
                        // The stored metadata still describes the row when its issue facts cannot be read.
                        return new(sequence, snapshot, null, language);
                    }

                    if (facts.Count is not null)
                    {
                        return new(sequence, snapshot, null, language, facts);
                    }
                }
                else if (CompositionRunReportJson.AssessReadCompleteness(root, cancellationToken) !=
                    CompositionRunReportJson.ReadCompleteness.Unknown)
                {
                    return new(sequence, snapshot, null, language);
                }
            }
            catch (Exception exception) when (IsReportMaterializationException(exception))
            {
                reportFailure(exception.Message);
                return null;
            }
        }

        report = TryReadHistoryReport(snapshot, language, isLatest: sequence == 1, cancellationToken, reportFailure);
        if (report is null)
        {
            return null;
        }

        if (!hasMetadata || report.IsOutcomeUnknown)
        {
            return CreateReportHistoryEntry(sequence, report, snapshot.ReportJson, language);
        }

        // Only a parsed report can supply missing columns. A load error has no JSON projection.
        (int? Count, bool? Blocking, bool? Warnings) legacyIssues =
            snapshot.Metadata.IssueCount is null && report.ReportJsonUtf8ByteCount is not null
                ? (report.IssueCount, report.HasPrimaryIssue, report.HasWarnings) : default;
        return new(sequence, snapshot, report.ReportJsonUtf8ByteCount, language, legacyIssues);
    }

    private static ReportReviewViewModel? TryReadHistoryReport(
        ReportHistorySnapshot snapshot, ShellLanguage language, bool isLatest, CancellationToken cancellationToken,
        Action<string>? reportFailure = null)
    {
        if (string.IsNullOrWhiteSpace(snapshot.ReportJson))
        {
            return null;
        }
        try
        {
            return ReportReviewViewModel.FromJsonCancellable(snapshot.ReportJson, snapshot.ReviewSourceName,
                snapshot.OutputArtifactPath, language, cancellationToken);
        }
        catch (Exception exception) when (IsReportMaterializationException(exception))
        {
            reportFailure?.Invoke(exception.Message);
            if (!isLatest || snapshot.Metadata == ReportHistoryMetadataSnapshot.Empty)
            {
                return null;
            }

            // A stored summary can still be shown for valid JSON with an unreadable report shape.
            try
            {
                using var document = JsonDocument.Parse(snapshot.ReportJson);
                cancellationToken.ThrowIfCancellationRequested();
                return ReportReviewViewModel.Error(snapshot.SourceName, exception.Message, language: language);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    private void ShowReportHistory()
    {
        if (CanOpenReportHistory)
        {
            _beforeOpen();
            SetReportModalOpen(showHistory: true);
            NotifyReportModalOpened();
        }
    }

    private void CloseReportHistory()
    {
        if (!IsReportHistoryViewOpen)
        {
            return;
        }

        CancelReportHistoryReopen();
        IsReportHistoryViewOpen = false;
        NotifyReportViewModeChanged();
    }

    private async Task OpenReportHistoryEntryAsync(
        ReportHistoryEntryViewModel? entry,
        CancellationToken cancellationToken)
    {
        if (entry is null)
        {
            return;
        }

        long generation = BeginReportProjection(preserveHistoryReopen: true);
        ReportHistorySnapshot snapshot = entry.ToSnapshot();
        ReportReviewViewModel report;
        try
        {
            report = LoadedReport;
            if (!IsLoadedReviewOf(snapshot))
            {
                report = await ProjectReportAsync(snapshot.ReportJson, snapshot.ReviewSourceName,
                    snapshot.OutputArtifactPath, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (WindowPublication is not null && !await WindowPublication.WaitToPublishAsync(
                () => IsCurrentReportProjection(generation) && ReportHistoryEntries.Contains(entry), cancellationToken))
        {
            return;
        }
        if (!IsCurrentReportProjection(generation))
        {
            return;
        }

        if (ReferenceEquals(report, LoadedReport))
        {
            ShowReport();
            return;
        }
        LoadedReport = report;
        LoadedReportJson = snapshot.ReportJson;
        _beforeOpen();
        SetReportModalOpen(showHistory: false);
        NotifyReportChanged();
        NotifyReportModalOpened();
    }

    private bool IsLoadedReviewOf(ReportHistorySnapshot snapshot)
    {
        return LoadedReport.Language == Text.Language && LoadedReport.ReportJsonUtf8ByteCount is not null &&
            LoadedReport.InspectionSnapshot is null && MatchesHistorySnapshot(snapshot, LoadedReport, LoadedReportJson);
    }

    private static bool MatchesHistorySnapshot(ReportHistorySnapshot snapshot, ReportReviewViewModel report, string json)
    {
        return snapshot.ReviewSourceName == report.SourceName && snapshot.OutputArtifactPath == report.OutputArtifactPath &&
            snapshot.ReportJson == json;
    }

    private void ClearReportHistory()
    {
        if (HasReportHistory)
        {
            CancelReportHistoryReopen();
            ReportHistoryEntries.Clear();
            NotifyReportHistoryChanged();
        }
    }

    private void RemoveReportHistoryEntry(ReportHistoryEntryViewModel? entry)
    {
        if (entry is null || !ReportHistoryEntries.Remove(entry))
        {
            return;
        }

        CancelReportHistoryReopen();
        NotifyReportHistoryChanged();
        if (!HasReportHistory)
        {
            IsReportHistoryViewOpen = false;
            NotifyReportViewModeChanged();
        }
    }

    private void CaptureLoadedReportInHistory()
    {
        if (HasLoadedReport)
        {
            AddReportHistoryEntry(CreateReportHistoryEntry(LoadedReport, LoadedReportJson));
        }
    }

    private ReportHistoryEntryViewModel CreateReportHistoryEntry(ReportReviewViewModel report, string reportJson)
    {
        return CreateReportHistoryEntry(_reportHistorySequence + 1, report, reportJson, Text.Language);
    }

    private static ReportHistoryEntryViewModel CreateReportHistoryEntry(
        int sequence, ReportReviewViewModel report, string reportJson, ShellLanguage language)
    {
        return new(sequence, CreateReportHistorySnapshot(report, reportJson), report.ReportJsonUtf8ByteCount, language);
    }

    /// <summary>Adds the newest entry, then drops the oldest ones past the retention limits.</summary>
    private void AddReportHistoryEntry(ReportHistoryEntryViewModel entry)
    {
        if (!Persistence.AllowHistoryInsertion)
        {
            return;
        }
        _reportHistorySequence = entry.Sequence;
        PresentationObserver.Invoke(() => ReportHistoryEntries.Insert(0, entry));
        while (ReportHistoryEntries.Count > MaxReportHistoryEntries ||
               (ReportHistoryEntries.Count > 1 && ReportHistoryTotalBytes > MaximumReportHistoryStorageBytes))
        {
            PresentationObserver.Invoke(() => ReportHistoryEntries.RemoveAt(ReportHistoryEntries.Count - 1));
        }

        NotifyReportHistoryChanged();
    }

    private void NotifyReportHistoryChanged()
    {
        if (PendingHistoryDeletion is { } pending)
        {
            PendingHistoryDeletion = ReportHistoryEntries.FirstOrDefault(entry => entry.Sequence == pending.Sequence);
        }
        // Keep the same ItemsSource while opening/closing detail; rebuilding on every
        // binding read recreates rows and resets the list's scroll/focus state.
        RunReportEntries = [.. ReportHistoryEntries.OrderByDescending(entry => entry.StartedAt).ThenByDescending(entry => entry.Sequence)];
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(RunReportSummary)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(RunReportEntries)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportHistoryEntries)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReportHistory)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsReportHistoryEmpty)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportHistoryCount)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportHistoryTotalBytes)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportHistoryStorageSummary)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReportHistoryStorageWarning)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReportHistoryStorageWarning)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(CanOpenReportHistory)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(CanClearReportHistory)));
        PresentationObserver.Invoke(ShowReportHistoryCommand.NotifyCanExecuteChanged);
        PresentationObserver.Invoke(ClearReportHistoryCommand.NotifyCanExecuteChanged);
        PresentationObserver.Invoke(OpenReportHistoryEntryAsyncCommand.NotifyCanExecuteChanged);
        PresentationObserver.Invoke(RemoveReportHistoryEntryCommand.NotifyCanExecuteChanged);
    }

    private void CancelReportHistoryReopen()
    {
        if (OpenReportHistoryEntryAsyncCommand.IsRunning)
        {
            _ = BeginReportProjection();
        }
    }

    private async Task RelocalizeLoadedReportAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            long requestVersion = Volatile.Read(ref _reportRelocalizationRequestVersion);
            long generation = Volatile.Read(ref _reportProjectionGeneration);
            string reportJson = LoadedReportJson;
            ReportReviewViewModel current = LoadedReport;
            ShellLanguage language = Text.Language;
            if (string.IsNullOrWhiteSpace(reportJson))
            {
                if (current.RawStatus == "Load failed")
                {
                    LoadedReport = current.Relocalize(language, cancellationToken);
                    NotifyReportChanged();
                }
                ApplyHistoryLanguage(language, null);
                return;
            }

            ReportHistoryEntryViewModel[] entries = [.. ReportHistoryEntries];
            using var iteration = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _ = Interlocked.Exchange(ref _reportRelocalizationIterationCancellation, iteration);
            try
            {
                ReportReviewViewModel localized = await ProjectReportAsync(
                    selected => current.Relocalize(selected, iteration.Token), iteration.Token);
                Dictionary<int, ReportHistoryEntryViewModel> translated = await Task.Run(() =>
                {
                    var rows = new Dictionary<int, ReportHistoryEntryViewModel>();
                    foreach (ReportHistoryEntryViewModel entry in entries)
                    {
                        iteration.Token.ThrowIfCancellationRequested();
                        ReportHistorySnapshot snapshot = entry.ToSnapshot();
                        ReportReviewViewModel? report = MatchesHistorySnapshot(snapshot, current, reportJson)
                            ? localized : TryReadHistoryReport(snapshot, language, isLatest: entry.Sequence == 1, iteration.Token);
                        if (report is not null)
                        {
                            rows.Add(entry.Sequence, CreateReportHistoryEntry(entry.Sequence, report, entry.ReportJson, language));
                        }
                    }
                    return rows;
                }, iteration.Token);

                bool IsCurrent()
                {
                    return IsCurrentReportProjection(generation) && LoadedReportJson == reportJson;
                }

                if ((WindowPublication is null || await WindowPublication.WaitToPublishAsync(IsCurrent, iteration.Token)) &&
                    IsCurrent())
                {
                    LoadedReport = localized;
                    ApplyHistoryLanguage(language, translated);
                }
            }
            catch (OperationCanceledException) when (iteration.IsCancellationRequested)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
            catch (Exception exception) when (IsReportMaterializationException(exception))
            {
                return;
            }
            finally
            {
                _ = Interlocked.CompareExchange(ref _reportRelocalizationIterationCancellation, null, iteration);
            }

            if (requestVersion == Volatile.Read(ref _reportRelocalizationRequestVersion))
            {
                return;
            }
        }
    }

    private void ApplyHistoryLanguage(ShellLanguage language, Dictionary<int, ReportHistoryEntryViewModel>? translated)
    {
        for (int index = 0; index < ReportHistoryEntries.Count; index++)
        {
            ReportHistoryEntryViewModel entry = ReportHistoryEntries[index];
            ReportHistoryEntries[index] = translated?.GetValueOrDefault(entry.Sequence) ?? entry.WithLanguage(language);
        }
        if (translated is not null)
        {
            NotifyReportChanged();
        }
        NotifyReportHistoryChanged();
    }

    private static ReportHistorySnapshot CreateReportHistorySnapshot(
        ReportReviewViewModel report,
        string reportJson)
    {
        return new ReportHistorySnapshot(
            report.SourceName,
            reportJson,
            report.OutputArtifactPath,
            new ReportHistoryMetadataSnapshot(
                report.Title,
                report.RawStatus,
                CreateReportHistoryContext(report),
                report.IsOutputNotGenerated
                    ? "No output generated"
                    : string.IsNullOrWhiteSpace(report.OutputFileName)
                    ? "No output"
                    : $"{report.OutputFileName} / {report.OutputSize} bytes",
                report.OutputHashLabel,
                report.HasPostbuildInvocations
                    ? FormatReportHistoryCount(report.PostbuildInvocationCount, "command")
                    : "No external command",
                report.HasPrimaryIssue
                    ? FormatReportHistoryCount(report.BlockingIssueCount, "issue")
                    : report.HasWarnings
                        ? FormatReportHistoryCount(report.WarningCount, "warning")
                        : "No issue",
                $"{FormatReportHistoryCount(report.InputCount, "input")} / {FormatReportHistoryCount(report.OperationCount, "step")} / {FormatReportHistoryCount(report.MutationCount, "mutation")}",
                report.RunId,
                report.StartedAtUtc,
                report.IcId,
                report.ModeId,
                report.ExperienceId,
                report.CompositionKind,
                report.IsOutcomeUnknown ? null : report.IssueCount,
                report.IsOutcomeUnknown ? null : report.HasPrimaryIssue,
                report.IsOutcomeUnknown ? null : report.HasWarnings));
    }

    internal static ReportHistorySnapshot OmitDerivableReportHistoryMetadata(
        ReportHistorySnapshot snapshot)
    {
        var withoutMetadata = new ReportHistorySnapshot(
            snapshot.SourceName, snapshot.ReportJson, snapshot.OutputArtifactPath);
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            ReportReviewViewModel? report = TryReadHistoryReport(withoutMetadata, language, isLatest: false, CancellationToken.None);
            if (report is not null && CreateReportHistorySnapshot(report, snapshot.ReportJson).Metadata == snapshot.Metadata)
            {
                return withoutMetadata;
            }
        }
        return snapshot;
    }

    private static string CreateReportHistoryContext(ReportReviewViewModel report)
    {
        string workflow = string.IsNullOrWhiteSpace(report.CompositionKind) ? "Report" : report.CompositionKind;
        string experience = string.IsNullOrWhiteSpace(report.ExperienceId) ? report.SourceName : report.ExperienceId;
        string ic = string.IsNullOrWhiteSpace(report.IcId) ? "unknown IC" : report.IcId;
        return $"{workflow} / {experience} / {ic}";
    }

    private static string FormatReportHistoryCount(int count, string noun)
    {
        return count == 1 ? $"1 {noun}" : $"{count} {noun}s";
    }

    private static string FormatByteCount(long byteCount)
    {
        const double kib = 1024;
        const double mib = 1024 * kib;
        return byteCount >= mib
            ? $"{(byteCount / mib).ToString("0.0", CultureInfo.InvariantCulture)} MB"
            : byteCount >= kib
                ? $"{(byteCount / kib).ToString("0.0", CultureInfo.InvariantCulture)} KB"
                : $"{byteCount.ToString(CultureInfo.InvariantCulture)} B";
    }

    internal static bool TryRetainHistoryBytes(ref long retainedBytes, long candidateBytes)
    {
        // Always keep the newest report. Older reports must fit the remaining payload budget.
        if (retainedBytes > 0 && candidateBytes > MaximumReportHistoryStorageBytes - retainedBytes)
        {
            return false;
        }
        retainedBytes += candidateBytes;
        return true;
    }

    private sealed record PreparedReportHistory(
        IReadOnlyList<ReportHistoryEntryViewModel> Entries, ReportReviewViewModel LoadedReport,
        (string Source, string Reason)? Failure);
}
