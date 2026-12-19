using System.Text;
using System.Text.Json;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    public static ReportReviewViewModel FromJson(
        string json,
        string sourceName,
        string? outputArtifactPath = null,
        ShellLanguage language = ShellLanguage.English)
    {
        return FromJsonCore(
            json,
            sourceName,
            outputArtifactPath,
            inspectionSnapshot: null,
            language,
            CancellationToken.None);
    }

    internal static ReportReviewViewModel FromJsonCancellable(
        string json,
        string sourceName,
        string? outputArtifactPath,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        return FromJsonCore(
            json,
            sourceName,
            outputArtifactPath,
            inspectionSnapshot: null,
            language,
            cancellationToken);
    }

    internal static ReportReviewViewModel FromReportCancellable(
        CompositionRunReport report,
        bool suppressOutput,
        string sourceName,
        string? outputArtifactPath,
        CompositionRunInspectionSnapshot? inspectionSnapshot,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        return ReportReviewTypedProjector.Project(
            report,
            suppressOutput,
            sourceName,
            outputArtifactPath,
            inspectionSnapshot,
            language,
            cancellationToken);
    }

    internal static ReportReviewViewModel FromJsonCancellable(
        string json,
        string sourceName,
        string? outputArtifactPath,
        CompositionRunInspectionSnapshot? inspectionSnapshot,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        return FromJsonCore(
            json,
            sourceName,
            outputArtifactPath,
            inspectionSnapshot,
            language,
            cancellationToken);
    }

    private static ReportReviewViewModel FromJsonCore(
        string json,
        string sourceName,
        string? outputArtifactPath,
        CompositionRunInspectionSnapshot? inspectionSnapshot,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        var text = ShellTextResources.For(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        cancellationToken.ThrowIfCancellationRequested();
        byte[] utf8 = StrictUtf8.GetBytes(json);
        using var document = JsonDocument.Parse(utf8.AsMemory());
        JsonElement root = document.RootElement;
        bool unknown = CompositionRunReportJson.AssessReadCompleteness(root, cancellationToken) == CompositionRunReportJson.ReadCompleteness.Unknown &&
            root.ValueKind == JsonValueKind.Object;
        try
        {
            string profileId = GeneralMergeIds.ReadPersistedId(GetString(root, nameof(ProfileId)));
            string icId = GetString(root, nameof(IcId));
            string modeId = GeneralMergeIds.ReadPersistedId(GetString(root, nameof(ModeId)));
            string experienceId = GeneralMergeIds.ReadPersistedId(GetString(root, nameof(ExperienceId)));
            string compositionKind = GetString(root, nameof(CompositionKind));
            string runId = GetString(root, nameof(RunId));
            string startedAt = GetString(root, nameof(StartedAtUtc));
            string outputFileName = GetOutputString(root, "FileName");
            long outputSize = GetOutputLong(root, "Size");
            bool? outputCommitted = GetOutputCommitted(root);
            string outputSha256 = GetOutputString(root, "Sha256");
            IReadOnlyList<ReportLineViewModel> inputs = ParseInputs(root, cancellationToken);
            IReadOnlyList<ReportLineViewModel> operations = ParseOperations(root, language, cancellationToken);
            IReadOnlyList<ReportLineViewModel> mutations = ParseMutations(root, cancellationToken);
            OutputDifferenceProjection outputDifferences = ParseOutputDifferences(
                root,
                json,
                utf8,
                inspectionSnapshot?.OutputSpaceId ?? "reported-output",
                outputSize,
                language,
                cancellationToken);
            IReadOnlyList<ReportLineViewModel> issues = ParseIssues(root, language, cancellationToken);
            string status = unknown ? text.Get("UnknownLabel") : CreateStatus(issues, language);
            cancellationToken.ThrowIfCancellationRequested();

            return new ReportReviewViewModel(
                false,
                sourceName,
                utf8.LongLength,
                profileId,
                icId,
                modeId,
                experienceId,
                compositionKind,
                runId,
                startedAt,
                unknown ? text.Get("ReportIncomplete") : $"{profileId} ({icId})",
                unknown ? sourceName : $"{compositionKind} / {experienceId} / {Shorten(runId, 18)} / {ReportHistoryEntryViewModel.FormatRunDate(startedAt)}",
                status,
                ParseOutput(root),
                outputFileName,
                outputSize,
                outputCommitted,
                outputSha256,
                outputArtifactPath ?? string.Empty,
                inspectionSnapshot,
                inputs,
                operations,
                mutations,
                outputDifferences,
                issues,
                language,
                isOutcomeUnknown: unknown, capability: CompositionRunReportJson.ReadCapabilitySummary(root));
        }
        catch (Exception exception) when (unknown && exception is JsonException or InvalidOperationException or FormatException or OverflowException)
        {
            // Incomplete evidence may also contain unreadable nested rows; keep Raw without inventing facts.
            return Unknown(sourceName, utf8.LongLength, language);
        }
    }

    private static ReportReviewViewModel Unknown(string sourceName, long bytes, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return new ReportReviewViewModel(false, sourceName, bytes,
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
            text.Get("ReportIncomplete"), sourceName, text.Get("UnknownLabel"),
            string.Empty, string.Empty, 0, null, string.Empty, string.Empty, null,
            [], [], [], OutputDifferenceProjection.Empty, [], language, isOutcomeUnknown: true);
    }

    /// <summary>Creates an error report when JSON parsing or loading fails.</summary>
    public static ReportReviewViewModel Error(
        string sourceName,
        string message,
        string issueTitle = "report-json",
        string? status = null,
        ShellLanguage language = ShellLanguage.English)
    {
        var text = ShellTextResources.For(language);
        return new ReportReviewViewModel(
            false, sourceName, null,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            text.Get(issueTitle == "report-load" ? "ReportLoadFailedStatus" : "ReportLoadError"),
            sourceName,
            status ?? "report-json",
            string.Empty,
            string.Empty,
            0,
            null,
            string.Empty,
            string.Empty,
            null,
            [],
            [],
            [],
            OutputDifferenceProjection.Empty,
            [new ReportLineViewModel(issueTitle, text.Format(issueTitle == "report-load" ? "ReportLoadHint" : "ReportReadHint", sourceName),
                string.Empty, codeBlock: message, codeBlockLabel: text.Get("ReportOriginalDiagnostic"),
                issueSummary: text.Get(issueTitle == "report-load" ? "ReportLoadFailedStatus" : "ReportLoadError"))],
            language);
    }
}
