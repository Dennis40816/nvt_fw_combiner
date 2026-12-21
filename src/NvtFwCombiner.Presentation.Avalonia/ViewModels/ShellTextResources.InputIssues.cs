using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    internal string BuildIssueCaption => Get(nameof(BuildIssueCaption));
    internal string BuildBlockedTitle => Get(nameof(BuildBlockedTitle));

    internal string FormatAdditionalBuildBlockers(int count, string next)
    {
        return Format(count == 1 ? "AdditionalBuildBlockersSingle" : "AdditionalBuildBlockers", count, next);
    }

    internal IssueCardViewModel CreateInputIssueCard(AuthoringInputSlotStatus status, string subject)
    {
        bool error = status.InspectionLifecycle == AuthoringSlotLifecycle.Error;
        string code = status.InspectionIssueCode ?? string.Empty;
        (string Title, string Detail)? help = GetInputIssueHelp(code, error ? "error" : "warning", status.Inspection?.DiagnosticEvidence, status.Inspection);
        string summary = GetIgnoredTrailingInputDescription(status)
            ?? (code == InputArtifactInspectionIssueCodes.SourceUnreadable && status.FileStamp is null
                ? GetInputSlotInspectionStatus(status) : code == "DP_NONSTANDARD_SIZE_WARNING" ? help?.Detail : help?.Title)
            ?? GetInputSlotInspectionStatus(status);
        // Show short-file guidance once; keep typed facts in the existing action/detail row.
        bool incomplete = error && code == "input.source-view.incomplete" && status.Inspection is { } inspection &&
            inspection.ActualLength < inspection.RequiredEndExclusive;
        return CreateIssueCard(subject, incomplete ? InputTooShortStatus : summary, error) with
        {
            DiagnosticCode = code,
            Action = code == "DP_NONSTANDARD_SIZE_WARNING" || (error && code == InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable) ? string.Empty
                : incomplete ? help!.Value.Detail.Split(Environment.NewLine)[0]
                : error && code is InputArtifactInspectionIssueCodes.TpChipCountRequired or InputArtifactInspectionIssueCodes.TpChipCountUnreadable
                    ? help!.Value.Detail
                : error ? Get("InputErrorAction")
                    : Format("ConfirmInput", subject),
        };
    }

    private string InputTooShortStatus => Get(nameof(InputTooShortStatus));

    private string? GetIgnoredTrailingInputDescription(AuthoringInputSlotStatus status)
    {
        return status.InspectionLifecycle == AuthoringSlotLifecycle.Warning &&
            status.InspectionNextAction == CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes
            ? GetIgnoredTrailingInputDescription(status.Inspection) : null;
    }

    private string? GetIgnoredTrailingInputDescription(CompiledInputArtifactInspectionResult? result)
    {
        return result is
        {
            Severity: CompiledInputArtifactInspectionSeverity.Warning,
            NextAction: CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes,
            AcceptedSnapshotRange: { Length: > 0 } accepted,
            IgnoredTrailingRange: { Length: > 0 } ignored,
        } inspection ? Format("IgnoredTrailingInputDescription",
                FormatInputLength(inspection.ActualLength),
                FormatInputLength(accepted.Length),
                FormatInputLength(ignored.Length)) : null;
    }

    internal string BlockedInputDetail => Get(nameof(BlockedInputDetail));

    internal IssueCardViewModel CreateIssueCard(string subject, string summary, bool error)
    {
        return new IssueCardViewModel(
            Get("InputIssueCaption"),
            subject,
            summary,
            error ? Get("InputIssueBuildBlocked")
                : Get("InputIssueNonblocking"),
            error ? BlockedInputDetail : Get("InputIssueCheckBin"),
            error);
    }

    // Display help for typed diagnostics only; this does not classify input bytes or severity.
    internal (string Title, string Detail)? GetInputIssueHelp(string code, string severity,
        InputDiagnosticEvidence? evidence = null, CompiledInputArtifactInspectionResult? inspection = null,
        long? actualLength = null, IReadOnlyList<long>? expectedOuterLengths = null)
    {
        (string Title, string Detail)? help = severity.ToLowerInvariant() switch
        {
            "warning" => code switch
            {
                "DP_NONSTANDARD_SIZE_WARNING" => DpSizeWarningText.Get(Language,
                    inspection?.ActualLength ?? actualLength ?? evidence?.ActualLength,
                    inspection?.ExpectedOuterLengths ?? expectedOuterLengths),
                "DP_UNIFORM_CONTENT_WARNING" => UniformInputHelp("DP", evidence),
                "TP_UNIFORM_CONTENT_WARNING" => UniformInputHelp("TP", evidence),
                "LDC_UNIFORM_CONTENT_WARNING" => UniformInputHelp("LDC", evidence),
                _ => ExclusiveMergeWarningText.Find(Language, code),
            },
            "error" => code switch
            {
                "composition.script.output-length-changed" => (
                    Get("ScriptOutputLengthChanged"), Get("ScriptOutputLengthChangedDetail")),
                "composition.script.preparation-required" or "composition.script.settings-changed" or
                    "composition.script.sequence-refused" => (Get("ScriptRunRefused"), Get("ScriptRunRefusedDetail")),
                InputArtifactInspectionIssueCodes.TpChipCountRequired => (
                    Get("InputIssueTpChipCountRequired"),
                    Get("InputIssueTpChipCountRequiredDetail")),
                InputArtifactInspectionIssueCodes.TpChipCountUnreadable => (
                    Get("InputIssueTpChipCountUnreadable"),
                    Get("InputIssueTpChipCountUnreadableDetail")),
                "input.inspection.extension-not-accepted" => (
                    Get("InputIssueExtensionRejected"),
                    Get("InputIssueExtensionRejectedDetail")),
                InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable => (
                    Get("InputIssuePrerequisiteUnavailable"),
                    string.Empty),
                "input.inspection.source-unreadable" or "input.artifact.read-failed" => (
                    Get("InputIssueUnreadable"),
                    Get("InputIssueUnreadableDetail")),
                "input.artifact.content-snapshot-mismatch" => (
                    Get("InputIssueChanged"),
                    Get("InputIssueChangedDetail")),
                "input.binding.missing" => (
                    Get("InputIssueMissing"),
                    Get("InputIssueMissingDetail")),
                CompositionIssueCodes.InputAddressSpaceLengthMismatch => (
                    Get("InputIssueSizeMismatch"),
                    Get("InputIssueSizeMismatchDetail") +
                    (evidence?.ActualLength is { } length ? Environment.NewLine + FormatLengthFacts(
                        length, evidence.RequiredEndExclusive, hex: true, evidence.AllowedLengths)
                        : string.Empty)),
                "input.source-view.incomplete" => (
                    Get("InputIssueTooShort"),
                    Get("InputIssueTooShortDetail")),
                _ => null,
            },
            _ => null,
        };

        if (severity.Equals("error", StringComparison.OrdinalIgnoreCase) && code == "input.source-view.incomplete" &&
            (evidence?.ActualLength ?? inspection?.ActualLength) is { } actual &&
            (evidence?.RequiredEndExclusive ?? inspection?.RequiredEndExclusive) is { } required && actual < required)
        {
            string title = evidence is null ? InputTooShortStatus : $"{GetInputArtifactRoleLabel(evidence.AddressSpaceId)} (≥ {FormatInputLength(required)}) · {InputTooShortStatus}";
            return (title, Get("InputIssueRequiredPrefix") + FormatInputLength(required) +
                Environment.NewLine + FormatLengthFacts(actual, required, hex: false) +
                (evidence?.SourceRange is { Length: > 0 } sourceRange
                    ? Environment.NewLine + FormatDiagnosticRange(evidence.AddressSpaceId, sourceRange)
                    : string.Empty));
        }
        return help;
    }

    // The one length facts line; hex adds the form in which Base sizes are compared (0x37000, 0x40000).
    private string FormatLengthFacts(long actual, long? required, bool hex,
        IReadOnlyList<long>? allowed = null)
    {
        string[] sizes = Array.ConvertAll<long, string>(
            [actual, required ?? 0, (required ?? 0) - actual, .. allowed ?? []],
            value => FormatInvariant("ReportOutputBytes", value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)) +
                (hex ? FormattableString.Invariant($" (0x{value:X})") : string.Empty));
        string facts = required > actual
            ? Format("InputIssueLengthFacts", sizes[0], sizes[1], sizes[2])
            : Format("InputIssueActualLength", sizes[0]);
        return allowed is null ? facts
            : facts + Get("InputIssueAllowedPrefix") + string.Join(" / ", sizes[3..]);
    }

    private string FormatDiagnosticRange(string addressSpaceId, ByteRange range)
    {
        return Get("InputIssueFirstFailingRange") +
            FormattableString.Invariant($": {addressSpaceId} [0x{range.Start:X}, 0x{range.EndExclusive:X}) ({range.Length:N0} bytes)");
    }

    private (string Title, string Detail) UniformInputHelp(string input, InputDiagnosticEvidence? evidence)
    {
        if (evidence?.RepeatedByte is { } value && evidence.SourceRange is { Length: > 0 } range)
        {
            string title = Format("InputIssueUniformValue", input, value);
            return (title, title + ". " + Get("InputIssueUniformValueDetail") + Environment.NewLine +
                FormatDiagnosticRange(evidence.AddressSpaceId, range));
        }
        return (
            Format("InputIssueRepeatedData", input),
            Format("InputIssueRepeatedDataDetail", input));
    }
}
