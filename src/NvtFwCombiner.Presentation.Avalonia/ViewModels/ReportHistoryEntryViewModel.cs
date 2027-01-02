using System.Globalization;
using System.Text;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>One compact session-local report snapshot that materializes a full review only when opened.</summary>
internal sealed class ReportHistoryEntryViewModel
{
    private readonly ReportHistorySnapshot snapshot;
    private readonly ShellLanguage _language;
    private readonly (int? Count, bool? Blocking, bool? Warnings) _issues;

    internal ReportHistoryEntryViewModel(
        int sequence,
        ReportHistorySnapshot snapshot,
        long? reportJsonUtf8ByteCount,
        ShellLanguage language,
        (int? Count, bool? Blocking, bool? Warnings) legacyIssues = default,
        DateTimeOffset? startedAt = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentOutOfRangeException.ThrowIfNegative(reportJsonUtf8ByteCount ?? 0);
        if (snapshot.Metadata == ReportHistoryMetadataSnapshot.Empty)
        {
            throw new ArgumentException("Report history metadata must be materialized before creating an entry.", nameof(snapshot));
        }

        this.snapshot = snapshot;
        _language = language;
        _issues = snapshot.Metadata.IssueCount is null ? legacyIssues :
            (snapshot.Metadata.IssueCount, snapshot.Metadata.HasBlockingIssues, snapshot.Metadata.HasWarnings);
        Sequence = sequence;
        StartedAt = startedAt ?? ParseStartedAt(snapshot.Metadata.StartedAtUtc);
        var text = ShellTextResources.For(language);
        Status = text.GetReportActionStatus(hasLoadedReport: true, snapshot.Metadata.Status);
        // The result column is narrow: a failed load shows a short label there and the full sentence in its tooltip.
        bool readFailed = snapshot.Metadata.Status == "report-json";
        bool loadFailed = Status == text.ReportLoadFailedStatus || readFailed;
        ResultLabel = loadFailed ? text.ReportLoadFailedLabel : Status;
        MessageCenterResultLabel = IsError && !loadFailed ? text.ToolchainFailedLabel : ResultLabel;
        ResultDetail = loadFailed ? string.Join("\n", Status, text.Format("ReportSourceFacts", snapshot.SourceName),
            text.Get(readFailed ? "ReportReadHint" : "ReportLoadHint")) : null;
        StoredByteCount = GetStoredByteCount(snapshot, reportJsonUtf8ByteCount);
    }

    internal static long GetStoredByteCount(ReportHistorySnapshot snapshot, long? reportJsonUtf8ByteCount = null)
    {
        return (reportJsonUtf8ByteCount ?? Encoding.UTF8.GetByteCount(snapshot.ReportJson)) +
            Encoding.UTF8.GetByteCount(snapshot.OutputArtifactPath);
    }

    internal ReportHistoryEntryViewModel WithLanguage(ShellLanguage language)
    {
        return new(Sequence, snapshot, null, language, _issues, StartedAt);
    }

    public int Sequence { get; }

    public string SequenceLabel => $"#{Sequence}";

    public string Title => snapshot.Metadata.Title;

    public string Status { get; }

    public string ResultLabel { get; }

    /// <summary>The Message Center has a separate Issues column for the count.</summary>
    public string MessageCenterResultLabel { get; }

    public string? ResultDetail { get; }

    public DateTimeOffset? StartedAt { get; }

    public string RunDate => FormatRunDate(StartedAt);

    internal static string FormatRunDate(DateTimeOffset? startedAt)
    {
        return startedAt?.ToLocalTime().ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture) ?? "—";
    }

    internal static DateTimeOffset? ParseStartedAt(string startedAtUtc)
    {
        return DateTimeOffset.TryParse(startedAtUtc, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out DateTimeOffset date) ? date : null;
    }

    public string Ic => string.IsNullOrWhiteSpace(snapshot.Metadata.IcId) ? "—" : snapshot.Metadata.IcId;

    public string RunType => ShellTextResources.SupportMatrixWorkflowValue(
        !string.IsNullOrWhiteSpace(snapshot.Metadata.ExperienceId) ? snapshot.Metadata.ExperienceId :
        !string.IsNullOrWhiteSpace(snapshot.Metadata.ModeId) ? snapshot.Metadata.ModeId :
        !string.IsNullOrWhiteSpace(snapshot.Metadata.CompositionKind) ? snapshot.Metadata.CompositionKind : "—", _language);

    public string Issues => _issues.Count?.ToString(CultureInfo.InvariantCulture) ?? "—";

    /// <summary>Only a known zero count is muted in the Issues column.</summary>
    public bool HasZeroIssues => _issues.Count == 0;

    public bool IsSuccess => _issues is (_, false, false);
    public bool IsWarning => _issues is (_, false, true);
    public bool IsError => _issues.Blocking == true;

    public string Context => snapshot.Metadata.Context;

    public string Output => snapshot.Metadata.Output;

    public string OutputHash => snapshot.Metadata.OutputHash;

    /// <summary>External processor command summary.</summary>
    public string CommandSummary => snapshot.Metadata.CommandSummary;

    public string IssueSummary => snapshot.Metadata.IssueSummary;

    public string SourceName => snapshot.SourceName;

    public string ReportJson => snapshot.ReportJson;

    public string ArtifactPath => snapshot.OutputArtifactPath;

    /// <summary>UTF-8 bytes retained by this history entry's persisted string payloads.</summary>
    public long StoredByteCount { get; }

    /// <summary>Exports this entry as a persistable local history snapshot.</summary>
    public ReportHistorySnapshot ToSnapshot()
    {
        return snapshot;
    }
}
