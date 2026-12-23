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
        ArgumentNullException.ThrowIfNull(report);
        cancellationToken.ThrowIfCancellationRequested();
        return Present(
            ReportReadModel.FromReport(report, suppressOutput, cancellationToken),
            sourceName,
            reportJsonUtf8ByteCount: null,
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
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        cancellationToken.ThrowIfCancellationRequested();
        byte[] utf8 = StrictUtf8.GetBytes(json);
        using var document = JsonDocument.Parse(utf8.AsMemory());
        JsonElement root = document.RootElement;
        bool unknown = CompositionRunReportJson.AssessReadCompleteness(root, cancellationToken) == CompositionRunReportJson.ReadCompleteness.Unknown &&
            root.ValueKind == JsonValueKind.Object;
        try
        {
            return Present(
                ReadReport(root, json, utf8, unknown, cancellationToken),
                sourceName,
                utf8.LongLength,
                outputArtifactPath,
                inspectionSnapshot,
                language,
                cancellationToken);
        }
        catch (Exception exception) when (unknown && exception is JsonException or InvalidOperationException or FormatException or OverflowException)
        {
            // Incomplete evidence may also contain unreadable nested rows; keep Raw without inventing facts.
            return Unknown(sourceName, utf8.LongLength, language);
        }
    }

    private static ReportReadModel ReadReport(
        JsonElement root,
        string json,
        byte[] utf8,
        bool unknown,
        CancellationToken cancellationToken)
    {
        string profileId = GeneralMergeIds.ReadPersistedId(GetString(root, nameof(ProfileId)));
        string icId = GetString(root, nameof(IcId));
        string modeId = GeneralMergeIds.ReadPersistedId(GetString(root, nameof(ModeId)));
        string experienceId = GeneralMergeIds.ReadPersistedId(GetString(root, nameof(ExperienceId)));
        string compositionKind = GetString(root, nameof(CompositionKind));
        string runId = GetString(root, nameof(RunId));
        string startedAt = GetString(root, nameof(StartedAtUtc));
        ReportOutputRead? output = ParseOutput(root);
        return new(
            profileId,
            icId,
            modeId,
            experienceId,
            compositionKind,
            runId,
            startedAt,
            output,
            ParseInputs(root, cancellationToken),
            ParseOperations(root, cancellationToken),
            ParseMutations(root, cancellationToken),
            ParseOutputDifferences(root, json, utf8, output?.Size ?? 0, cancellationToken),
            ParseIssues(root, cancellationToken),
            CompositionRunReportJson.ReadCapabilitySummary(root),
            unknown);
    }

    /// <summary>The only projection of a report, whether it was read from a typed result or from JSON.</summary>
    private static ReportReviewViewModel Present(
        ReportReadModel report,
        string sourceName,
        long? reportJsonUtf8ByteCount,
        string? outputArtifactPath,
        CompositionRunInspectionSnapshot? inspectionSnapshot,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        var text = ShellTextResources.For(language);
        bool unknown = report.IsOutcomeUnknown;
        ReportOutputRead? output = report.Output;
        List<ReportLineViewModel> inputs = ReportReadModel.Map(report.Inputs, CreateInputLine, cancellationToken);
        List<ReportLineViewModel> operations = ReportReadModel.Map(
            report.Operations, operation => CreateOperationLine(operation, text), cancellationToken);
        List<ReportLineViewModel> mutations = ReportReadModel.Map(report.Mutations, CreateMutationLine, cancellationToken);
        OutputDifferenceProjection outputDifferences = CreateOutputDifferenceProjection(
            report.Differences,
            inspectionSnapshot?.OutputSpaceId ?? "reported-output",
            output?.Size ?? 0,
            language,
            cancellationToken);
        List<ReportLineViewModel> issues = ReportReadModel.Map(
            report.Issues, issue => CreateIssueLine(issue, language), cancellationToken);
        string status = unknown ? text.Get("UnknownLabel") : CreateStatus(issues, language);
        cancellationToken.ThrowIfCancellationRequested();

        return new ReportReviewViewModel(
            false,
            sourceName,
            reportJsonUtf8ByteCount,
            report.ProfileId,
            report.IcId,
            report.ModeId,
            report.ExperienceId,
            report.CompositionKind,
            report.RunId,
            report.StartedAtUtc,
            unknown ? text.Get("ReportIncomplete") : $"{report.ProfileId} ({report.IcId})",
            unknown ? sourceName : $"{report.CompositionKind} / {report.ExperienceId} / {Shorten(report.RunId, 18)} / {ReportHistoryEntryViewModel.FormatRunDate(report.StartedAtUtc)}",
            status,
            FormatOutput(output),
            output?.FileName ?? string.Empty,
            output?.Size ?? 0,
            output?.Committed,
            output?.Sha256 ?? string.Empty,
            outputArtifactPath ?? string.Empty,
            inspectionSnapshot,
            inputs,
            operations,
            mutations,
            outputDifferences,
            issues,
            language,
            isOutcomeUnknown: unknown,
            capability: report.Capability);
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
                issueTitle, codeBlock: message, codeBlockLabel: text.Get("ReportOriginalDiagnostic"),
                issueSummary: text.Get(issueTitle == "report-load" ? "ReportLoadFailedStatus" : "ReportLoadError"))],
            language);
    }
}
