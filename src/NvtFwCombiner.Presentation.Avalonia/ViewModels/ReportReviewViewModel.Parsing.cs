using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static List<ReportInputRead> ParseInputs(
        JsonElement root,
        CancellationToken cancellationToken)
    {
        return !root.TryGetProperty(nameof(Inputs), out JsonElement inputs) ||
            inputs.ValueKind != JsonValueKind.Array
            ? []
            : ReportReadModel.Map(
                inputs.EnumerateArray(),
                static input => new ReportInputRead(
                    GetString(input, "AddressSpaceId"),
                    GetString(input, "ArtifactId"),
                    GetLong(input, "Size")),
                cancellationToken);
    }

    private static ReportLineViewModel CreateInputLine(ReportInputRead input)
    {
        (string addressSpaceId, string artifactId, long size) = input;
        return new ReportLineViewModel(
            FormatInputTitle(addressSpaceId, artifactId),
            string.IsNullOrWhiteSpace(artifactId) ? addressSpaceId : artifactId,
            addressSpaceId,
            classification: ClassifyInput(addressSpaceId),
            inputRole: FormatInputRole(addressSpaceId),
            inputSizeLabel: $"{size} bytes",
            inputAddressSpace: addressSpaceId);
    }

    private static List<ReportMutationRead> ParseMutations(
        JsonElement root,
        CancellationToken cancellationToken)
    {
        return !root.TryGetProperty(nameof(Mutations), out JsonElement mutations) ||
            mutations.ValueKind != JsonValueKind.Array
            ? []
            : ReportReadModel.Map(
                mutations.EnumerateArray(),
                static mutation => new ReportMutationRead(
                    GetString(mutation, "OperationId"),
                    GetString(mutation, "TargetSpaceId"),
                    GetRangeOrNull(mutation, "TargetRange") ?? string.Empty,
                    GetLong(mutation, "ChangedByteCount"),
                    GetString(mutation, "BeforeSha256"),
                    GetString(mutation, "AfterSha256")),
                cancellationToken);
    }

    private static ReportLineViewModel CreateMutationLine(ReportMutationRead mutation)
    {
        return new ReportLineViewModel(
            mutation.OperationId,
            $"{mutation.TargetSpaceId} {mutation.TargetRange} changed={mutation.ChangedByteCount}",
            $"{mutation.BeforeSha256} -> {mutation.AfterSha256}");
    }

    private static List<ReportIssueRead> ParseIssues(
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!root.TryGetProperty(nameof(Issues), out JsonElement issues) || issues.ValueKind != JsonValueKind.Array)
        {
            return [];
        }
        Dictionary<int, InputDiagnosticEvidence?> diagnostics = ParseInputDiagnostics(root, issues.GetArrayLength(), cancellationToken);
        (string Code, long Actual, long[] Expected)? dpWarning = ParseDpWarningFacts(root);
        var result = new List<ReportIssueRead>();
        foreach (JsonElement issue in issues.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            string code = GetString(issue, "Code");
            string severity = GetStringOrNull(issue, "Severity") ??
                GetStringOrNull(issue, "severity") ??
                LegacySeverityForIssueCode(code);
            result.Add(new ReportIssueRead(
                code,
                GetString(issue, "Message"),
                GetStringOrNull(issue, "OperationId") ?? "run",
                severity,
                diagnostics.GetValueOrDefault(result.Count),
                dpWarning is { } facts && code == facts.Code ? facts.Actual : null,
                dpWarning is { } matching && code == matching.Code ? matching.Expected : null));
        }
        return result;
    }

    private static ReportLineViewModel CreateIssueLine(ReportIssueRead issue, ShellLanguage language)
    {
        (string code, string message, string operationId, string severity, InputDiagnosticEvidence? evidence,
            long? actualLength, IReadOnlyList<long>? expectedOuterLengths) = issue;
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

    private static ReportOutputRead? ParseOutput(JsonElement root)
    {
        if (!root.TryGetProperty(nameof(Output), out JsonElement output) || output.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        bool? committed = output.TryGetProperty("Committed", out JsonElement committedElement) &&
                          committedElement.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? committedElement.GetBoolean()
            : null;
        return new(GetString(output, "FileName"), GetLong(output, "Size"), committed, GetString(output, "Sha256"));
    }

    private static string FormatOutput(ReportOutputRead? output)
    {
        if (output is null)
        {
            return ShellTextResources.Neutral.NoOutputLabel;
        }

        string committed = output.Committed is { } value ? value ? "committed" : "preview" : "unknown";
        return $"{output.FileName} / {output.Size} bytes / {committed}";
    }
}
