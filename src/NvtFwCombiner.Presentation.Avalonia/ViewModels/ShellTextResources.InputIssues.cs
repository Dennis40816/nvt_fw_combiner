using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    internal string BuildIssueCaption => Get(nameof(BuildIssueCaption));
    internal string BuildBlockedTitle => Get(nameof(BuildBlockedTitle));

    internal string FormatAdditionalBuildBlockers(int count, string next)
    {
        return Format(count == 1 ? "AdditionalBuildBlockersSingle" : "AdditionalBuildBlockers", count, next);
    }

    internal IssueCardViewModel CreateInputIssueCard(AuthoringInputSlotStatus status, string subject, string? fileName = null)
    {
        bool error = status.InspectionLifecycle == AuthoringSlotLifecycle.Error;
        string code = status.InspectionIssueCode ?? string.Empty;
        (string Title, string Detail)? help = GetInputIssueHelp(code, error ? "error" : "warning", status.Inspection?.DiagnosticEvidence, status.Inspection);
        string? trailing = GetIgnoredTrailingInputDescription(status);
        string summary = trailing ?? help?.Title ?? GetInputSlotInspectionStatus(status);
        string detail = trailing is not null ? Get("InputIssueCheckBin")
            : !error && code == InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown ? string.Empty
            : error && code.StartsWith("composition.script.", StringComparison.Ordinal) ? Get("InputErrorAction")
            : !error && code is not ("DP_NONSTANDARD_SIZE_WARNING" or "DP_UNIFORM_CONTENT_WARNING" or
                "TP_UNIFORM_CONTENT_WARNING" or "LDC_UNIFORM_CONTENT_WARNING") ? Format("ConfirmInput", subject)
            : help?.Detail ?? (error ? Get(status.FileStamp is null ? "InputIssueUnreadableDetail" : "InputErrorAction")
                : Format("ConfirmInput", subject));
        if (error && code == "input.artifact.content-snapshot-mismatch" && status.FileStamp is { } stamp)
        {
            detail = Format("InputIssueInspectedHash", stamp.Sha256[..16] + "…") + Environment.NewLine + detail;
        }
        bool hasLocation = code is "input.inspection.extension-not-accepted" or
            "input.inspection.source-unreadable" or "input.artifact.read-failed" or
            "input.artifact.content-snapshot-mismatch" or CompositionIssueCodes.InputAddressSpaceLengthMismatch or
            "input.source-view.incomplete" or "DP_NONSTANDARD_SIZE_WARNING" or
            "DP_UNIFORM_CONTENT_WARNING" or "TP_UNIFORM_CONTENT_WARNING" or "LDC_UNIFORM_CONTENT_WARNING" ||
            (help is null && code != InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown);
        if (!string.IsNullOrEmpty(fileName) && (hasLocation || trailing is not null))
        {
            if (trailing is not null)
            {
                summary = trailing.Replace("\n", "\n" + fileName + " · ", StringComparison.Ordinal);
            }
            else
            {
                detail = fileName + (detail.Contains('\n') ? " · " : Environment.NewLine) + detail;
            }
        }
        return CreateIssueCard(subject, summary, error) with
        {
            DiagnosticCode = code,
            Action = detail,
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
                FormatInputLength(ignored.Length),
                FormattableString.Invariant($"{inspection.AddressSpaceId} [0x{accepted.Start:X}, 0x{accepted.EndExclusive:X})"),
                FormattableString.Invariant($"{inspection.AddressSpaceId} [0x{ignored.Start:X}, 0x{ignored.EndExclusive:X})")) : null;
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
            error && (summary == FirmwareInspectionStaleFileStatus || summary == EventBufferFormatInvalidLabel ||
                summary == Get("InputBlockedReason")) ? string.Empty
                : error ? BlockedInputDetail : Get("InputIssueCheckBin"),
            error);
    }

    // The one code-to-text mapping of INX Footer refusals: a title key, then its Facts and Detail keys.
    internal static string? VendorFooterIssueKey(string code)
    {
        return code switch
        {
            VendorFooterReader.ValueMismatchIssueCode => "InputIssueFooterValueMismatch",
            "input.vendor-footer.calculation-failed" => "InputIssueFooterNotChecked",
            _ => null,
        };
    }

    // Display help for typed diagnostics only; this does not classify input bytes or severity.
    internal (string Title, string Detail)? GetInputIssueHelp(string code, string severity,
        InputDiagnosticEvidence? evidence = null, CompiledInputArtifactInspectionResult? inspection = null,
        long? actualLength = null, IReadOnlyList<long>? expectedOuterLengths = null, string? rangeLabel = null)
    {
        (string Title, string Detail)? help = severity.ToLowerInvariant() switch
        {
            "warning" => code switch
            {
                "DP_NONSTANDARD_SIZE_WARNING" => DpSizeWarningText.Get(Language,
                    inspection?.ActualLength ?? actualLength ?? evidence?.ActualLength,
                    inspection?.ExpectedOuterLengths ?? expectedOuterLengths),
                "DP_UNIFORM_CONTENT_WARNING" => UniformInputHelp("DP", evidence, rangeLabel),
                "TP_UNIFORM_CONTENT_WARNING" => UniformInputHelp("TP", evidence, rangeLabel),
                "LDC_UNIFORM_CONTENT_WARNING" => UniformInputHelp("LDC", evidence, rangeLabel),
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
                    Get("InputIssueTpChipCountRequiredFacts") + Environment.NewLine + Get("InputIssueTpChipCountRequiredDetail")),
                InputArtifactInspectionIssueCodes.TpChipCountUnreadable => (
                    Get("InputIssueTpChipCountUnreadable"),
                    Get("InputIssueTpChipCountUnreadableFacts") + Environment.NewLine + Get("InputIssueTpChipCountUnreadableDetail")),
                "input.inspection.extension-not-accepted" => (
                    Get("InputIssueExtensionRejected"),
                    Get("InputIssueExtensionRejectedDetail")),
                InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable => (
                    Get("InputIssuePrerequisiteUnavailable"),
                    Get("InputIssuePrerequisiteUnavailableDetail")),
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
                    (evidence?.ActualLength is { } length ? FormatLengthFacts(
                        length, evidence.RequiredEndExclusive, hex: true, evidence.AllowedLengths) + Environment.NewLine
                        : string.Empty) + Get("InputIssueSizeMismatchDetail")),
                "input.source-view.incomplete" => (
                    Get("InputIssueTooShort"),
                    Get("InputIssueTooShortDetail")),
                _ => VendorFooterIssueKey(code) is { } footer
                    ? (Get(footer), Get(footer + "Facts") + Environment.NewLine + Get(footer + "Detail"))
                    : null,
            },
            _ => null,
        };

        return severity.Equals("error", StringComparison.OrdinalIgnoreCase) && code == "input.source-view.incomplete" &&
            (evidence?.ActualLength ?? inspection?.ActualLength) is { } actual &&
            (evidence?.RequiredEndExclusive ?? inspection?.RequiredEndExclusive) is { } required && actual < required
            ? (InputTooShortStatus, FormatLengthFacts(actual, required, hex: false) +
                (evidence?.SourceRange is { Length: > 0 } sourceRange
                    ? " · " + FormatDiagnosticRange(rangeLabel ?? evidence.AddressSpaceId, sourceRange)
                    : string.Empty) + Environment.NewLine + Get("InputIssueTooShortDetail"))
            : help;
    }

    // The one length facts line; hex adds the form in which Base sizes are compared (0x37000, 0x40000).
    private string FormatLengthFacts(long actual, long? required, bool hex,
        IReadOnlyList<long>? allowed = null)
    {
        string unit = Get("InputIssueBytesUnit");
        string[] sizes = Array.ConvertAll<long, string>(
            [actual, required ?? 0, (required ?? 0) - actual, .. allowed ?? []],
            value => FormatInvariant("ReportOutputBytes", value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)) +
                (hex ? FormattableString.Invariant($" (0x{value:X})") : string.Empty));
        string facts = required > actual
            ? Format("InputIssueLengthFacts", sizes[0], sizes[1], sizes[2])
            : Format("InputIssueActualLength", sizes[0]);
        return allowed is not { Count: > 0 } ? facts
            : facts + Get("InputIssueAllowedPrefix") + string.Join(" / ", sizes[3..]);
    }

    private string FormatDiagnosticRange(string label, ByteRange range)
    {
        return Get("InputIssueFirstFailingRange") + ":\u00a0" + (label.Length == 0 ? "" : label + " ") +
            FormattableString.Invariant($"[0x{range.Start:X}, 0x{range.EndExclusive:X}) ({range.Length:N0}\u00a0{Get("InputIssueBytesUnit")})");
    }

    private (string Title, string Detail) UniformInputHelp(string input, InputDiagnosticEvidence? evidence, string? rangeLabel)
    {
        if (evidence?.SourceRange is not { Length: > 0 } range)
        {
            return (Format("InputIssueRepeatedData", input), Get("InputIssueRepeatedDataDetail"));
        }
        string location = FormatDiagnosticRange(rangeLabel ?? evidence.AddressSpaceId, range);
        return evidence.RepeatedByte is { } value
            ? (Format("InputIssueUniformValue", input), Format("InputIssueUniformValueFacts", value, location) +
                Environment.NewLine + Get("InputIssueUniformValueDetail"))
            : (Format("InputIssueRepeatedData", input), location + Environment.NewLine + Get("InputIssueRepeatedDataDetail"));
    }
}
