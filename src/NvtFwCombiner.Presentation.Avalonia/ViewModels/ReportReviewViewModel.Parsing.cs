using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using ScriptDisposition = NvtFwCombiner.Application.UserScripts.UserScriptSequenceDisposition;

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
                    GetLong(input, "Size"),
                    Path.GetFileName(GetStringOrNull(input, "OriginalFileName"))),
                cancellationToken);
    }

    private static ReportLineViewModel CreateInputLine(ReportInputRead input)
    {
        (string addressSpaceId, string artifactId, long size, _) = input;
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
                    GetRangeOrNull(mutation, "TargetRange"),
                    GetLong(mutation, "ChangedByteCount"),
                    GetString(mutation, "BeforeSha256"),
                    GetString(mutation, "AfterSha256")),
                cancellationToken);
    }

    private static ReportLineViewModel CreateMutationLine(ReportMutationRead mutation)
    {
        return new ReportLineViewModel(
            mutation.OperationId,
            $"{mutation.TargetSpaceId} {FormatRange(mutation.TargetRange)} changed={mutation.ChangedByteCount}",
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
        (string Code, long Actual, long[] Expected, string? Slot)? dpWarning = ParseDpWarningFacts(root);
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
                dpWarning is { } matching && code == matching.Code ? matching.Expected : null,
                dpWarning is { } source && code == source.Code ? source.Slot : null,
                ParseOverlap(issue)));
        }
        return result;
    }

    private static ReportLineViewModel CreateIssueLine(ReportIssueRead issue, ShellLanguage language,
        ReportReadModel? report = null, string sourceName = "")
    {
        string code = issue.Code;
        string severity = issue.Severity.ToLowerInvariant();
        InputDiagnosticEvidence? evidence = issue.Evidence;
        ShellTextResources text = ShellTextResources.For(language);
        IReadOnlyList<ReportInputRead> inputs = report?.Inputs ?? [];
        string? space = evidence?.AddressSpaceId ?? (code.StartsWith("input.", StringComparison.Ordinal) ? issue.OperationId : null);
        string? fileName = inputs.FirstOrDefault(input => input.AddressSpaceId == space ||
            input.ArtifactId == issue.SourceSlotId || input.AddressSpaceId == issue.SourceSlotId)?.FileName;
        (string Title, string Detail)? help = text.GetInputIssueHelp(
            code, severity, evidence, actualLength: issue.ActualLength, expectedOuterLengths: issue.ExpectedOuterLengths,
            rangeLabel: string.Empty);
        string badge = severity switch
        {
            CompositionIssueSeverity.Error => text.Get("ErrorLabel"),
            CompositionIssueSeverity.Warning => text.Get("WarningLabel"),
            CompositionIssueSeverity.Info => text.Get("InfoLabel"),
            _ => severity,
        };
        string? title = help?.Title ?? CreateNextStepTitle(code, text);
        string summary = title ?? text.Get(severity switch
        {
            CompositionIssueSeverity.Warning => "ReportUnknownWarning",
            CompositionIssueSeverity.Info => "ReportUnknownInfo",
            _ => "ReportUnknownIssue",
        });
        string detail = help?.Detail ?? (title is null ? text.Get("ReportUnknownIssueHint") : CreateIssueAction(code, severity, text));
        string? location = fileName;
        if (code == AFlashCodeDeliveryFailed)
        {
            location = text.Get("ReportPartialDeliveryFacts");
        }
        else if (code == CompositionIssueCodes.InputAddressSpaceLengthMismatch)
        {
            detail = string.Join(Environment.NewLine, detail.Split(Environment.NewLine).SkipLast(1)
                .Append(text.Get("ReportFixInputSizeHint")));
        }
        else if (code == CompositionIssueCodes.InputAddressSpaceTruncated)
        {
            location = text.FormatReportInputFacts(evidence, fileName, truncated: true);
        }
        else if (code == CompositionIssueCodes.ExecutionExclusiveMergeEqualValues && issue.Overlap is { } overlap)
        {
            string names = string.Join(", ", inputs.Where(input => overlap.Slots.Contains(input.ArtifactId))
                .Select(input => input.FileName).OfType<string>());
            string range = $"[0x{overlap.Start:X}, 0x{overlap.End:X})";
            location = names.Length > 0 ? text.Format("ReportInputSizeFacts", names, range) : range;
        }
        else if (code == CompositionRunIssueCodes.ScriptSequenceRefused)
        {
            location = report?.Scripts.FirstOrDefault(step => step.Disposition == ScriptDisposition.Failed).Name;
        }
        else if (code == CompositionRunIssueCodes.ScriptOutputLengthChanged && report is not null &&
            report.Scripts.FirstOrDefault(step => step.Disposition == ScriptDisposition.Ran).Before is { } before &&
            report.Scripts.LastOrDefault(step => step.Disposition == ScriptDisposition.Ran).After is { } after)
        {
            location = text.FormatInvariant("ReportScriptLengths", before, after);
        }
        else if (title is null)
        {
            location = severity == CompositionIssueSeverity.Warning ? sourceName : string.Join(", ", inputs.Select(input => input.FileName).OfType<string>());
        }
        if (!string.IsNullOrEmpty(location))
        {
            detail = location + (detail.Contains('\n') ? " · " : Environment.NewLine) + detail;
        }
        string context = string.Join(" · ", new[] { issue.OperationId, evidence?.AddressSpaceId, report?.ProfileId, report?.ModeId }.OfType<string>());
        return new ReportLineViewModel(code, detail, issue.OperationId,
            codeBlock: $"{text.Get("ReportCode")}{(language == ShellLanguage.ChineseTraditional ? "：" : ": ")}{code} · {context}\n{issue.Message}",
            severity: issue.Severity, issueSummary: summary, badges: [new(badge)],
            diagnosticEvidence: evidence, inputFileName: fileName);
    }

    private static List<(ScriptDisposition? Disposition, string? Name, long? Before, long? After)> ParseScripts(
        JsonElement root, CancellationToken cancellationToken)
    {
        return GetValueOrNull(root, "UserScripts") is { ValueKind: JsonValueKind.Object } scripts &&
            GetValueOrNull(scripts, "Audit") is { ValueKind: JsonValueKind.Array } audit
            ? ReportReadModel.Map(audit.EnumerateArray(), static step => (
                GetString(step, "Disposition") switch
                {
                    nameof(ScriptDisposition.Ran) => ScriptDisposition.Ran,
                    nameof(ScriptDisposition.Failed) => ScriptDisposition.Failed,
                    _ => (ScriptDisposition?)null,
                },
                GetValueOrNull(step, "Script") is { ValueKind: JsonValueKind.Object } script
                    ? Path.GetFileName(GetStringOrNull(script, "Name")) : null,
                DiagnosticLong(step, "OriginalLength"), DiagnosticLong(step, "ResultLength")), cancellationToken)
            : [];
    }

    private static (long Start, long End, IReadOnlyList<string> Slots)? ParseOverlap(JsonElement issue)
    {
        return GetValueOrNull(issue, "ExclusiveMergeOverlap") is { ValueKind: JsonValueKind.Object } overlap &&
            GetValueOrNull(overlap, "Ranges") is { ValueKind: JsonValueKind.Array } ranges && ranges.GetArrayLength() > 0 &&
            TryGetRange(ranges[0], "Range") is { } range &&
            DiagnosticLong(range, "Start") is { } start && DiagnosticLong(range, "EndExclusive") is { } end &&
            GetValueOrNull(ranges[0], "SlotIds") is { ValueKind: JsonValueKind.Array } slots
            ? (start, end, [.. slots.EnumerateArray().Select(static slot => slot.ToString())]) : null;
    }

    private static (string Code, long Actual, long[] Expected, string? Slot)? ParseDpWarningFacts(JsonElement root)
    {
        if (!root.TryGetProperty("SourceEnvelope", out JsonElement envelope) || envelope.ValueKind != JsonValueKind.Object ||
            !envelope.TryGetProperty("UnexpectedLengthIssueCode", out JsonElement code) || code.ValueKind != JsonValueKind.String ||
            (DiagnosticLong(envelope, "ActualSourceLength") is not long actualLength &&
                (!envelope.TryGetProperty("ActualOutputLength", out JsonElement output) || !output.TryGetInt64(out actualLength))) ||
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
        return (code.GetString() ?? string.Empty, actualLength, lengths, GetStringOrNull(envelope, "SourceSlotId"));
    }

    private static string LegacySeverityForIssueCode(string code)
    {
        return string.Equals(code, CompositionIssueCodes.InputAddressSpaceTruncated, StringComparison.Ordinal)
            ? CompositionIssueSeverity.Warning
            : CompositionIssueSeverity.Error;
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
