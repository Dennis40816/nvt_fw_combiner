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
        (string Title, string Detail)? help = GetInputIssueHelp(code, error ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning,
            status.Inspection?.DiagnosticEvidence, status.Inspection, cardSubject: subject);
        string? trailing = GetIgnoredTrailingInputDescription(status, fileName);
        string summary = trailing ?? help?.Title ?? GetInputSlotInspectionStatus(status, subject);
        string detail = trailing is not null ? Get("InputIssueCheckBin")
            : !error && code == InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown ? string.Empty
            : error && code.StartsWith("composition.script.", StringComparison.Ordinal) ? Get("InputErrorAction")
            : !error && code is not ("DP_NONSTANDARD_SIZE_WARNING" or "DP_UNIFORM_CONTENT_WARNING" or
                "TP_UNIFORM_CONTENT_WARNING" or "LDC_UNIFORM_CONTENT_WARNING") ? Get("InputIssueCheckBin")
            : help?.Detail ?? (error ? Get(status.FileStamp is null ? "InputIssueUnreadableDetail" : "InputErrorAction")
                : Get("InputIssueCheckBin"));
        if (error && code == CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch && status.FileStamp is { } stamp)
        {
            detail = Format("InputIssueInspectedHash", stamp.Sha256[..16] + "…") + Environment.NewLine + detail;
        }
        bool hasLocation = code is InputArtifactInspectionIssueCodes.TpChipCountRequired or
            InputArtifactInspectionIssueCodes.TpChipCountUnreadable or InputArtifactInspectionIssueCodes.ExtensionNotAccepted or
            InputArtifactInspectionIssueCodes.SourceUnreadable or CompositionPlanningIssueCodes.InputArtifactReadFailed or
            CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch or CompositionIssueCodes.InputAddressSpaceLengthMismatch or
            "input.source-view.incomplete" or "DP_NONSTANDARD_SIZE_WARNING" or
            "DP_UNIFORM_CONTENT_WARNING" or "TP_UNIFORM_CONTENT_WARNING" or "LDC_UNIFORM_CONTENT_WARNING" ||
            (help is null && code != InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown);
        if (trailing is null && hasLocation && !string.IsNullOrEmpty(fileName))
        {
            detail = detail.Contains('\n') ? FileFacts(fileName, detail) : fileName + Environment.NewLine + detail;
        }
        return CreateIssueCard(subject, summary, error, detail, code);
    }

    private string InputTooShortStatus => Get(nameof(InputTooShortStatus));

    private string? GetIgnoredTrailingInputDescription(AuthoringInputSlotStatus status, string? fileName)
    {
        return status.InspectionLifecycle == AuthoringSlotLifecycle.Warning &&
            status.InspectionNextAction == CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes
            ? GetIgnoredTrailingInputDescription(status.Inspection, fileName ?? string.Empty) : null;
    }

    private string? GetIgnoredTrailingInputDescription(CompiledInputArtifactInspectionResult? result, string? cardFile = null)
    {
        if (result is not
            {
                Severity: CompiledInputArtifactInspectionSeverity.Warning,
                NextAction: CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes,
                AcceptedSnapshotRange: { Length: > 0 } accepted,
                IgnoredTrailingRange: { Length: > 0 } ignored,
            } inspection)
        {
            return null;
        }
        string prefix = cardFile is null ? inspection.AddressSpaceId + " " : string.Empty;
        string description = Format("IgnoredTrailingInputDescription", FormatInputLength(inspection.ActualLength),
            FormatInputLength(accepted.Length), FormatInputLength(ignored.Length),
            prefix + AuthoringByteRangeCodec.FormatHalfOpenRange(accepted),
            prefix + AuthoringByteRangeCodec.FormatHalfOpenRange(ignored));
        return string.IsNullOrEmpty(cardFile) ? description : description.Replace("\n", "\n" + cardFile + " · ", StringComparison.Ordinal);
    }

    internal string BlockedInputDetail => Get(nameof(BlockedInputDetail));

    // The card details use the same message as the Issues row.
    internal IssueMessage? GetAuthoringMessage(FirmwareSlotViewModel slot)
    {
        if (slot.InputAuthoringIssues is not [{ } issue, ..])
        {
            return null;
        }

        string reason = issue.Arguments is [CompositionIssueCodes.CommonFwVersionRequired or CompositionIssueCodes.CommonFwVersionBelowMinimum, ..]
            ? issue.Arguments[0] : issue.Code;
        return reason switch
        {
            CompositionIssueCodes.CommonFwVersionBelowMinimum => new(Get("InputCommonFwTooOld"),
                FileFacts(slot.FileName, Get("InputCommonFwMinimum")), null, null, null, null,
                Format("InputCommonFwAction", slot.Title), issue.Code),
            CompositionIssueCodes.CommonFwVersionRequired => new(Get("InputCommonFwUnreadable"), slot.FileName,
                null, null, null, null, Get("InputActionSelectCompatibleInput"), issue.Code),
            InputArtifactInspectionIssueCodes.TpChipCountRequired or InputArtifactInspectionIssueCodes.TpChipCountUnreadable
                when GetInputIssueHelp(reason, issue.Severity, cardSubject: slot.Title) is { } help =>
                new(slot.SemanticStateDetail, slot.FileName, null, null, null, null, help.Detail, issue.Code),
            _ => null,
        };
    }

    internal IssueCardViewModel CreateIssueCard(FirmwareSlotViewModel slot)
    {
        bool error = slot.IsSemanticStateError;
        string summary = slot.SemanticStateDetail;
        if (slot.InputAuthoringIssues.Count == 0 && summary.Contains('\n'))
        {
            return CreateIssueCard(slot.Title, summary, error, string.Empty, string.Empty);
        }

        IssueMessage? message = GetAuthoringMessage(slot);
        string action = message?.Action ?? Get(error ? "InputErrorAction" : "InputIssueCheckBin");
        string? facts = message?.ValueSentence ?? slot.FileName;
        return CreateIssueCard(slot.Title, message?.Headline ?? summary, error,
            facts is null ? action : facts + Environment.NewLine + action,
            message?.Code ?? string.Join(Environment.NewLine, slot.InputAuthoringIssues.Select(static item => item.Message)));
    }

    private IssueCardViewModel CreateIssueCard(string subject, string summary, bool error, string detail, string code)
    {
        return new(Get("InputIssueCaption"), subject, summary, Get(error ? "InputIssueBuildBlocked" : "InputIssueNonblocking"),
            detail, error, code);
    }

    internal static string FileFacts(string? file, string facts)
    {
        return file is null ? facts : file + " · " + facts;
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
        long? actualLength = null, IReadOnlyList<long>? expectedOuterLengths = null, string? rangeLabel = null, string? cardSubject = null)
    {
        (string Title, string Detail)? help = severity.ToLowerInvariant() switch
        {
            CompositionIssueSeverity.Warning => code switch
            {
                "DP_NONSTANDARD_SIZE_WARNING" => DpSizeWarningText.Get(Language,
                    inspection?.ActualLength ?? actualLength ?? evidence?.ActualLength,
                    inspection?.ExpectedOuterLengths ?? expectedOuterLengths),
                "DP_UNIFORM_CONTENT_WARNING" => UniformInputHelp("DP", evidence, rangeLabel, cardSubject is not null),
                "TP_UNIFORM_CONTENT_WARNING" => UniformInputHelp("TP", evidence, rangeLabel, cardSubject is not null),
                "LDC_UNIFORM_CONTENT_WARNING" => UniformInputHelp("LDC", evidence, rangeLabel, cardSubject is not null),
                _ => ExclusiveMergeWarningText.Find(Language, code),
            },
            CompositionIssueSeverity.Error => code switch
            {
                CompositionRunIssueCodes.ScriptOutputLengthChanged => (
                    Get("ScriptOutputLengthChanged"), Get("ScriptOutputLengthChangedDetail")),
                CompositionRunIssueCodes.ScriptPreparationRequired or CompositionRunIssueCodes.ScriptSettingsChanged or
                    CompositionRunIssueCodes.ScriptSequenceRefused => (Get("ScriptRunRefused"), Get("ScriptRunRefusedDetail")),
                InputArtifactInspectionIssueCodes.TpChipCountRequired => (
                    Get("InputIssueTpChipCountRequired"),
                    (cardSubject is null ? Get("InputIssueTpChipCountRequiredFacts") + Environment.NewLine : string.Empty) +
                    Get("InputIssueTpChipCountRequiredDetail")),
                InputArtifactInspectionIssueCodes.TpChipCountUnreadable => (
                    Get("InputIssueTpChipCountUnreadable"),
                    (cardSubject is null ? Get("InputIssueTpChipCountUnreadableFacts") + Environment.NewLine : string.Empty) +
                    Get("InputIssueTpChipCountUnreadableDetail")),
                InputArtifactInspectionIssueCodes.ExtensionNotAccepted => (
                    Get("InputIssueExtensionRejected"),
                    Get("InputIssueExtensionRejectedDetail")),
                InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable => (
                    Get("InputIssuePrerequisiteUnavailable"),
                    (cardSubject is null ? string.Empty : Format("InputIssuePrerequisiteInput", cardSubject) + Environment.NewLine) +
                    Get("InputIssuePrerequisiteUnavailableDetail")),
                InputArtifactInspectionIssueCodes.SourceUnreadable or CompositionPlanningIssueCodes.InputArtifactReadFailed => (
                    Get("InputIssueUnreadable"),
                    Get("InputIssueUnreadableDetail")),
                CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch => (
                    Get("InputIssueChanged"),
                    Get("InputIssueChangedDetail")),
                CompositionRunIssueCodes.InputBindingMissing => (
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

        return severity.Equals(CompositionIssueSeverity.Error, StringComparison.OrdinalIgnoreCase) && code == "input.source-view.incomplete" &&
            (evidence?.ActualLength ?? inspection?.ActualLength) is { } actual &&
            (evidence?.RequiredEndExclusive ?? inspection?.RequiredEndExclusive) is { } required && actual < required
            ? (InputTooShortStatus, FormatLengthFacts(actual, required, hex: false) +
                (evidence?.SourceRange is { Length: > 0 } sourceRange
                    ? " · " + (cardSubject is null ? FormatDiagnosticRange(rangeLabel ?? evidence.AddressSpaceId, sourceRange)
                        : Format("InputRequiredRange", AuthoringByteRangeCodec.FormatHalfOpenRange(sourceRange)))
                    : string.Empty) + Environment.NewLine + Get("InputIssueTooShortDetail"))
            : help;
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
        return allowed is not { Count: > 0 } ? facts
            : facts + Get("InputIssueAllowedPrefix") + string.Join(" / ", sizes[3..]);
    }

    private string FormatDiagnosticRange(string label, ByteRange range)
    {
        return Get("InputIssueFirstFailingRange") + ":\u00a0" + (label.Length == 0 ? "" : label + " ") +
            FormattableString.Invariant($"{AuthoringByteRangeCodec.FormatHalfOpenRange(range)} ({range.Length:N0}\u00a0{Get("InputIssueBytesUnit")})");
    }

    private (string Title, string Detail) UniformInputHelp(string input, InputDiagnosticEvidence? evidence, string? rangeLabel, bool card)
    {
        if (evidence?.SourceRange is not { Length: > 0 } range)
        {
            return (Format("InputIssueRepeatedData", input), Get("InputIssueRepeatedDataDetail"));
        }
        if (evidence.RepeatedByte is not { } value)
        {
            return (Format("InputIssueRepeatedData", input), (card ? string.Empty
                : FormatDiagnosticRange(rangeLabel ?? evidence.AddressSpaceId, range) + Environment.NewLine) +
                Get("InputIssueRepeatedDataDetail"));
        }
        string facts = card ? Format("InputUniformRange", value, AuthoringByteRangeCodec.FormatHalfOpenRange(range))
            : Format("InputIssueUniformValueFacts", value, FormatDiagnosticRange(rangeLabel ?? evidence.AddressSpaceId, range));
        return (Format("InputIssueUniformValue", input), facts + Environment.NewLine + Get("InputIssueUniformValueDetail"));
    }
}
