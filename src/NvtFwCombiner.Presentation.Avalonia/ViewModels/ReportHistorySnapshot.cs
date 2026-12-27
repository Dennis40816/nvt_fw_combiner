namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Serializable report history data that can restore a report without re-running workflows.</summary>
internal sealed class ReportHistorySnapshot(
    string sourceName,
    string reportJson,
    string outputArtifactPath,
    ReportHistoryMetadataSnapshot? metadata = null)
{
    public string SourceName { get; } = sourceName ?? throw new ArgumentNullException(nameof(sourceName));

    internal string ReviewSourceName => string.IsNullOrWhiteSpace(SourceName) ? "persisted report" : SourceName;

    public string ReportJson { get; } = reportJson ?? throw new ArgumentNullException(nameof(reportJson));

    // Keep local source paths with the session, outside the exported report and persisted history.
    internal IReadOnlyList<string> ProtectedPaths { get; init; } =
        string.IsNullOrWhiteSpace(outputArtifactPath) ? [] : [outputArtifactPath];

    public string OutputArtifactPath { get; } = outputArtifactPath ??
        throw new ArgumentNullException(nameof(outputArtifactPath));

    /// <summary>Persisted audit summary derived from the report JSON for fast history review.</summary>
    public ReportHistoryMetadataSnapshot Metadata { get; } = metadata ?? ReportHistoryMetadataSnapshot.Empty;
}

/// <summary>UI-local report history summary. The original report JSON remains the contract source of truth.</summary>
internal sealed record ReportHistoryMetadataSnapshot(
    string Title,
    string Status,
    string Context,
    string Output,
    string OutputHash,
    string CommandSummary,
    string IssueSummary,
    string EvidenceSummary,
    string RunId,
    string StartedAtUtc,
    string IcId,
    string ModeId,
    string ExperienceId,
    string CompositionKind,
    int? IssueCount = null,
    bool? HasBlockingIssues = null,
    bool? HasWarnings = null)
{
    public static ReportHistoryMetadataSnapshot Empty { get; } = new(
        "", "", "", "", "", "", "", "", "", "", "", "", "", "");
}
