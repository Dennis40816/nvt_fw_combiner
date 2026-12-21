using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    internal static IReadOnlyList<ReportLineViewModel> ProjectInputs(
        IReadOnlyList<InputArtifactSummary> inputs,
        CancellationToken cancellationToken)
    {
        return ProjectLines(
            inputs,
            static input => CreateInputLine(input.AddressSpaceId, input.ArtifactId, input.Size),
            cancellationToken);
    }

    private static List<ReportLineViewModel> ParseInputs(
        JsonElement root,
        CancellationToken cancellationToken)
    {
        return !root.TryGetProperty(nameof(Inputs), out JsonElement inputs) ||
            inputs.ValueKind != JsonValueKind.Array
            ? []
            : ProjectLines(
                inputs.EnumerateArray(),
                static input => CreateInputLine(
                    GetString(input, "AddressSpaceId"),
                    GetString(input, "ArtifactId"),
                    GetLong(input, "Size")),
                cancellationToken);
    }

    private static ReportLineViewModel CreateInputLine(
        string addressSpaceId,
        string artifactId,
        long size)
    {
        return new ReportLineViewModel(
            FormatInputTitle(addressSpaceId, artifactId),
            string.IsNullOrWhiteSpace(artifactId) ? addressSpaceId : artifactId,
            addressSpaceId,
            classification: ClassifyInput(addressSpaceId),
            inputRole: FormatInputRole(addressSpaceId),
            inputSizeLabel: $"{size} bytes",
            inputAddressSpace: addressSpaceId);
    }

    private static List<ReportLineViewModel> ParseMutations(
        JsonElement root,
        CancellationToken cancellationToken)
    {
        return !root.TryGetProperty(nameof(Mutations), out JsonElement mutations) ||
            mutations.ValueKind != JsonValueKind.Array
            ? []
            : ProjectLines(
                mutations.EnumerateArray(),
                static mutation => CreateMutationLine(
                    GetString(mutation, "OperationId"),
                    GetString(mutation, "TargetSpaceId"),
                    GetRangeOrNull(mutation, "TargetRange") ?? string.Empty,
                    GetLong(mutation, "ChangedByteCount"),
                    GetString(mutation, "BeforeSha256"),
                    GetString(mutation, "AfterSha256")),
                cancellationToken);
    }

    internal static IReadOnlyList<ReportLineViewModel> ProjectMutations(
        IReadOnlyList<MutationRunSummary> mutations,
        CancellationToken cancellationToken)
    {
        return ProjectLines(
            mutations,
            static mutation => CreateMutationLine(
                    mutation.OperationId,
                    mutation.TargetSpaceId,
                    AuthoringByteRangeCodec.FormatRange(mutation.TargetRange),
                    mutation.ChangedByteCount,
                    mutation.BeforeSha256,
                    mutation.AfterSha256),
            cancellationToken);
    }

    private static ReportLineViewModel CreateMutationLine(
        string operationId,
        string targetSpaceId,
        string targetRange,
        long changedByteCount,
        string beforeSha256,
        string afterSha256)
    {
        return new ReportLineViewModel(
            operationId,
            $"{targetSpaceId} {targetRange} changed={changedByteCount}",
            $"{beforeSha256} -> {afterSha256}");
    }

    private static List<ReportLineViewModel> ParseIssues(
        JsonElement root,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        if (!root.TryGetProperty(nameof(Issues), out JsonElement issues) || issues.ValueKind != JsonValueKind.Array)
        {
            return [];
        }
        Dictionary<int, InputDiagnosticEvidence?> diagnostics = ParseInputDiagnostics(root, issues.GetArrayLength(), cancellationToken);
        (string Code, long Actual, long[] Expected)? dpWarning = ParseDpWarningFacts(root);
        var result = new List<ReportLineViewModel>();
        foreach (JsonElement issue in issues.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            string code = GetString(issue, "Code");
            string severity = GetStringOrNull(issue, "Severity") ??
                GetStringOrNull(issue, "severity") ??
                LegacySeverityForIssueCode(code);
            result.Add(CreateIssueLine(
                code,
                GetString(issue, "Message"),
                GetStringOrNull(issue, "OperationId") ?? "run",
                severity,
                language,
                diagnostics.GetValueOrDefault(result.Count),
                dpWarning is { } facts && code == facts.Code ? facts.Actual : null,
                dpWarning is { } matching && code == matching.Code ? matching.Expected : null));
        }
        return result;
    }

    internal static IReadOnlyList<ReportLineViewModel> ProjectIssues(
        IReadOnlyList<CompositionIssue> issues,
        ShellLanguage language,
        CancellationToken cancellationToken,
        IReadOnlyList<InputDiagnosticSummary>? inputDiagnostics = null,
        SourceEnvelopeRunSummary? sourceEnvelope = null)
    {
        Dictionary<int, InputDiagnosticEvidence?> diagnostics = IndexInputDiagnostics(inputDiagnostics, issues.Count);
        int index = 0;
        return ProjectLines(
            issues,
            issue => CreateIssueLine(
                    issue.Code,
                    issue.Message,
                    issue.OperationId ?? "run",
                    issue.Severity,
                    language,
                    diagnostics.GetValueOrDefault(index++),
                    sourceEnvelope is not null && issue.Code == sourceEnvelope.UnexpectedLengthIssueCode
                        ? sourceEnvelope.ActualOutputLength : null,
                    sourceEnvelope is not null && issue.Code == sourceEnvelope.UnexpectedLengthIssueCode
                        ? sourceEnvelope.ExpectedOuterLengths : null),
            cancellationToken);
    }

    private static List<ReportLineViewModel> ProjectLines<T>(
        IEnumerable<T> source,
        Func<T, ReportLineViewModel> project,
        CancellationToken cancellationToken)
    {
        List<ReportLineViewModel> lines = [];
        foreach (T item in source)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lines.Add(project(item));
        }

        return lines;
    }

    private static ReportLineViewModel CreateIssueLine(
        string code,
        string message,
        string operationId,
        string severity,
        ShellLanguage language,
        InputDiagnosticEvidence? evidence = null,
        long? actualLength = null,
        IReadOnlyList<long>? expectedOuterLengths = null)
    {
        var text = ShellTextResources.For(language);
        (string Title, string Detail)? help = text.GetInputIssueHelp(
            code, severity, evidence, actualLength: actualLength, expectedOuterLengths: expectedOuterLengths);
        string badge = severity.ToLowerInvariant() switch
        {
            "error" => text.Get("ErrorLabel"),
            "warning" => text.Get("WarningLabel"),
            "info" => text.Get("InfoLabel"),
            _ => severity,
        };
        List<ReportLineFactViewModel> facts = [];
        if (evidence is not null)
        {
            facts.Add(new(text.Get("InputWord"), evidence.AddressSpaceId, isTechnical: true));
        }
        facts.Add(new(text.Get("ReportStep"), operationId, isTechnical: true));
        string summary = help?.Title ?? CreateNextStepTitle(new ReportLineViewModel(code, string.Empty, operationId), language);
        if (summary == text.Get("ReportStartWithIssue"))
        {
            summary = text.Get(severity == "warning" ? "ReportUnknownWarning" : "ReportUnknownIssue");
        }
        return new ReportLineViewModel(code, code == CompositionIssueCodes.InputAddressSpaceLengthMismatch
            // The input help ends with the card's next step; the report keeps the facts and names its own.
            ? string.Join(Environment.NewLine,
                [.. help?.Detail.Split(Environment.NewLine).SkipLast(1) ?? [], text.Get("ReportFixInputSizeHint")])
            : help?.Detail ?? text.Format("ReportUnknownIssueHint", operationId), operationId,
            codeBlock: $"{text.Get("ReportCode")}{(language == ShellLanguage.ChineseTraditional ? "：" : ": ")}{code}\n{message}",
            codeBlockLabel: text.Get("ReportOriginalDiagnostic"), severity: severity,
            issueSummary: summary, badges: [new(badge)], facts: facts,
            diagnosticEvidence: evidence);
    }

    private static (string Code, long Actual, long[] Expected)? ParseDpWarningFacts(JsonElement root)
    {
        if (!root.TryGetProperty("SourceEnvelope", out JsonElement envelope) || envelope.ValueKind != JsonValueKind.Object ||
            !envelope.TryGetProperty("UnexpectedLengthIssueCode", out JsonElement code) || code.ValueKind != JsonValueKind.String ||
            !envelope.TryGetProperty("ActualOutputLength", out JsonElement actual) || !actual.TryGetInt64(out long actualLength) ||
            !envelope.TryGetProperty("ExpectedOuterLengths", out JsonElement expected) || expected.ValueKind != JsonValueKind.Array)
        {
            return null;
        }
        long[] lengths = [];
        try
        {
            lengths = [.. expected.EnumerateArray().Select(static length => length.GetInt64())];
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException or OverflowException)
        {
            return null;
        }
        return (code.GetString() ?? string.Empty, actualLength, lengths);
    }

    private static string LegacySeverityForIssueCode(string code)
    {
        return string.Equals(code, CompositionIssueCodes.InputAddressSpaceTruncated, StringComparison.Ordinal)
            ? "warning"
            : "error";
    }

    private static string ClassifyInput(string addressSpaceId)
    {
        return addressSpaceId.Contains(ReportInputClassifications.BaseSearchTerm, StringComparison.OrdinalIgnoreCase) ||
            addressSpaceId.Contains(ReportInputClassifications.ReferenceSearchTerm, StringComparison.OrdinalIgnoreCase)
            ? ReportInputClassifications.Base
            : addressSpaceId.Contains(ReportInputClassifications.CtrlRamSearchTerm, StringComparison.OrdinalIgnoreCase)
                ? ReportInputClassifications.CtrlRam
                : ReportInputClassifications.Other;
    }

    private static string FormatInputRole(string addressSpaceId)
    {
        return ClassifyInput(addressSpaceId) switch
        {
            ReportInputClassifications.Base => ReportInputClassifications.Base,
            ReportInputClassifications.CtrlRam => ReportInputClassifications.RoleReplacement,
            _ => ReportInputClassifications.RoleInput,
        };
    }

    private static string FormatInputTitle(string addressSpaceId, string artifactId)
    {
        string source = string.IsNullOrWhiteSpace(artifactId) ? addressSpaceId : artifactId;
        return ClassifyInput(addressSpaceId) == ReportInputClassifications.Base
            ? ShellTextResources.Neutral.Get("ReportBaseFlashImage")
            : DynamicCtrlRamReplacementIds.TryFormatDisplayLabel(source, out string ctrlRamLabel)
                ? ctrlRamLabel
                : source;
    }

    private static string ParseOutput(JsonElement root)
    {
        if (!root.TryGetProperty(nameof(Output), out JsonElement output) || output.ValueKind != JsonValueKind.Object)
        {
            return ShellTextResources.Neutral.NoOutputLabel;
        }

        string committed = output.TryGetProperty("Committed", out JsonElement committedElement) &&
                           committedElement.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? committedElement.GetBoolean() ? "committed" : "preview"
            : "unknown";
        return $"{GetString(output, "FileName")} / {GetLong(output, "Size")} bytes / {committed}";
    }

    internal static string ProjectOutput(OutputArtifactSummary? output)
    {
        return output is null
            ? ShellTextResources.Neutral.NoOutputLabel
            : $"{output.FileName} / {output.Size} bytes / {(output.Committed ? "committed" : "preview")}";
    }

    private static string GetOutputString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(nameof(Output), out JsonElement output) && output.ValueKind == JsonValueKind.Object
            ? GetString(output, propertyName)
            : string.Empty;
    }

    private static long GetOutputLong(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(nameof(Output), out JsonElement output) && output.ValueKind == JsonValueKind.Object
            ? GetLong(output, propertyName)
            : 0;
    }

    private static bool? GetOutputCommitted(JsonElement root)
    {
        return root.TryGetProperty(nameof(Output), out JsonElement output) &&
               output.ValueKind == JsonValueKind.Object &&
               output.TryGetProperty("Committed", out JsonElement committed) &&
               committed.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? committed.GetBoolean()
            : null;
    }
}
