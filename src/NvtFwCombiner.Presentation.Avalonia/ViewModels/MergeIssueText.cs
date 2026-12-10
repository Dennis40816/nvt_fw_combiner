// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized sentences and coordinate labels from unchanged typed owner details.</summary>
internal static class MergeIssueText
{
    internal static IssueListItem Format(string key, CompositionIssue issue,
        ShellTextResources text, Func<string, string?> locationName, IEnumerable<string>? affectedInputs = null,
        bool inputRefusal = false)
    {
        string? input = issue.OperationId is { } id ? locationName(id) : null;
        return new(key, issue.Severity == CompositionIssueSeverity.Error ? IssueListSeverity.Error : IssueListSeverity.Warning,
            inputRefusal ? text.GetInputIssueHelp(issue.Code, issue.Severity)?.Title ?? UnnamedInputSentence(issue.Severity, text)
                : AbMergeIssueText.Sentence(issue.Code, text.Language),
            affectedInputs ?? (input is null ? [] : [input]), 1, [issue.Code]);
    }

    internal static IssueListItem Format(string key, CompiledInputArtifactInspectionFinding finding,
        ShellTextResources text, Func<string, string?> locationName)
    {
        (string Title, string Detail)? help = text.GetInputIssueHelp(finding.Identity.IssueCode, finding.Severity, finding.DiagnosticEvidence);
        return new(key, finding.Severity == CompositionIssueSeverity.Error ? IssueListSeverity.Error : IssueListSeverity.Warning,
            help?.Title ?? (finding.NextAction == CompiledInputArtifactInspectionNextAction.None
                ? UnnamedInputSentence(finding.Severity, text) : InputAction(finding.NextAction, text)),
            [Location(finding.ToLocation(), text, locationName)], 1,
            [finding.Identity.IssueCode, help?.Detail ?? InputAction(finding.NextAction, text)]);
    }

    internal static IssueListItem Format(string key, CompositionIssueOccurrence[] members,
        ShellTextResources text, Func<string, string?>? locationName)
    {
        CompositionIssueOccurrence first = members[0];
        string[] chips = LocationChips(members, text, locationName);
        string[] details = [.. members.Select(occurrence => string.Join(Environment.NewLine,
            // The chips already name a single occurrence; a group repeats each place to tell members apart.
            new[] { members.Length > 1 ? string.Join(" · ", occurrence.Locations
                .Select(location => Location(location, text, locationName))
                .Where(static chip => chip.Length > 0).Distinct(StringComparer.Ordinal)) : string.Empty }
                .Concat(occurrence.Details.Select(detail => Detail(detail, occurrence, text)))
                .Where(static line => line.Length > 0)))];
        IssueListSeverity severity = first.Severity switch
        {
            CompositionIssueSeverity.Error => IssueListSeverity.Error,
            CompositionIssueSeverity.Warning => IssueListSeverity.Warning,
            _ => throw new ArgumentOutOfRangeException(nameof(members)),
        };
        return new(key, severity, Sentence(first, text, members.Length > 1), chips, members.Length,
            [first.OccurrenceId.Cause.Code, .. details]);
    }

    internal static string[] LocationChips(IEnumerable<CompositionIssueOccurrence> members,
        ShellTextResources text, Func<string, string?>? locationName)
    {
        return [.. members.SelectMany(static occurrence => occurrence.Locations)
            .Select(location => Location(location, text, locationName))
            .Where(static chip => chip.Length > 0).Distinct(StringComparer.Ordinal)];
    }

    private static string Sentence(CompositionIssueOccurrence occurrence, ShellTextResources text, bool grouped)
    {
        CompositionIssueDetail detail = occurrence.Details.FirstOrDefault(static detail =>
            detail is not CompositionIssueBlockerDetail) ?? occurrence.Details[0];
        return detail switch
        {
            CompositionIssueSelectedFileDetail selected => text.FormatGeneralSelectedFileWarning(selected.Issue),
            CompositionIssueInputDetail input => text.GetInputIssueHelp(occurrence.OccurrenceId.Cause.Code,
                occurrence.Severity, grouped ? null : input.Inspection?.DiagnosticEvidence, grouped ? null : input.Inspection)?.Title ??
                (input.NextAction == CompiledInputArtifactInspectionNextAction.None
                    ? UnnamedInputSentence(occurrence.Severity, text) : InputAction(input.NextAction, text)),
            CompositionIssueBlockerDetail blocker => text.FormatCapabilityActionBlocker(blocker.Blocker),
            CompositionIssueGeneralDetail general => GeneralSentence(general.Issue.Code, text),
            CompositionIssueNamingDetail => Pick(text, "Review the output file name.", "請確認輸出檔名。"),
            CompositionIssueSystemDetail => Pick(text, "Review the system diagnostic.", "請確認系統診斷。"),
            CompositionIssueTpSvnDetail => Pick(text, "Review the TP SVN metadata.", "請確認 TP SVN 中繼資料。"),
            _ => throw new ArgumentOutOfRangeException(nameof(occurrence)),
        };
    }

    private static string UnnamedInputSentence(string severity, ShellTextResources text)
    {
        return severity == CompositionIssueSeverity.Error
            ? Pick(text, "The selected input does not meet the requirements. Select a compatible BIN.",
                "所選輸入不符合要求，請選擇相容的 BIN。")
            : Pick(text, "Review the selected input.", "請確認所選輸入。");
    }

    private static string Detail(CompositionIssueDetail detail, CompositionIssueOccurrence occurrence, ShellTextResources text)
    {
        return detail switch
        {
            CompositionIssueSelectedFileDetail selected => text.FormatGeneralSelectedFileWarning(selected.Issue),
            CompositionIssueInputDetail input => PlannedOutputs(input, occurrence, text) +
                (text.GetInputIssueHelp(occurrence.OccurrenceId.Cause.Code,
                occurrence.Severity, input.Inspection is { } inspection && inspection.ActualLength < inspection.RequiredEndExclusive
                    ? null : input.Inspection?.DiagnosticEvidence, input.Inspection)?.Detail ??
                string.Join(Environment.NewLine, new[] { InputAction(input.NextAction, text),
                    InputFacts(input.Inspection, text) }.Where(static line => line.Length > 0))),
            // The generic blocker sentence adds nothing beside the owner detail of the same occurrence.
            CompositionIssueBlockerDetail blocker => occurrence.Details.Any(static other =>
                other is not CompositionIssueBlockerDetail)
                ? string.Empty : text.FormatCapabilityActionBlocker(blocker.Blocker),
            CompositionIssueGeneralDetail general => general.Issue.Message + Environment.NewLine +
                string.Join(" · ", general.Issue.MappingIds) +
                (general.Issue.Intersection is { } range ? " " + Range(range) : string.Empty),
            CompositionIssueNamingDetail naming => naming.Issue.Code,
            CompositionIssueSystemDetail system => system.Diagnostic.Code,
            CompositionIssueTpSvnDetail svn => svn.Observation.IssueCode ?? string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(detail)),
        };
    }

    private static string PlannedOutputs(CompositionIssueInputDetail input, CompositionIssueOccurrence occurrence,
        ShellTextResources text)
    {
        return input.Inspection is not { } inspection || inspection.ActualLength >= inspection.RequiredEndExclusive ||
            input.NextAction != CompiledInputArtifactInspectionNextAction.SelectCompatibleInput ? string.Empty :
            string.Concat(occurrence.References.Where(reference => reference.Detail == input)
                .SelectMany(static reference => reference.Locations).Select(static location => location.OutputWriteKey)
                .OfType<MemoryLayoutOutputWriteKey>().Distinct().Select(write =>
                    Pick(text, "Operation: ", "作業：") + write.OperationId + " · " +
                    Pick(text, "Planned output range: ", "預定輸出範圍：") + write.OutputRange.AddressSpaceId + " " +
                    Range(write.OutputRange.Range) + Environment.NewLine));
    }

    private static string InputFacts(CompiledInputArtifactInspectionResult? inspection, ShellTextResources text)
    {
        return inspection is null ? string.Empty : Pick(text,
            FormattableString.Invariant($"Input: {inspection.ActualLength:N0} bytes · Required end: 0x{inspection.RequiredEndExclusive:X}"),
            FormattableString.Invariant($"輸入：{inspection.ActualLength:N0} bytes · 必要結尾：0x{inspection.RequiredEndExclusive:X}"));
    }

    private static string InputAction(CompiledInputArtifactInspectionNextAction action, ShellTextResources text)
    {
        return action switch
        {
            CompiledInputArtifactInspectionNextAction.None => string.Empty,
            CompiledInputArtifactInspectionNextAction.SelectReadableInput => Pick(text, "Select a readable local BIN.", "請選擇可讀取的本機 BIN。"),
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput => Pick(text, "Select a complete, compatible BIN.", "請選擇完整且相容的 BIN。"),
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes => Pick(text, "Review the ignored trailing bytes.", "請確認將忽略的尾端位元組。"),
            CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength => Pick(text, "Review the input size.", "請確認輸入大小。"),
            CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion => text.AbUnknownVersionWarning,
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    private static string GeneralSentence(string code, ShellTextResources text)
    {
        return code switch
        {
            GeneralAuthoringIssueCodes.TargetIntersection => Pick(text, "Mappings write to overlapping output ranges.", "映射寫入的輸出範圍重疊。"),
            GeneralAuthoringIssueCodes.TargetOutOfBounds => Pick(text, "A mapping writes past the output end.", "映射寫入範圍超出輸出結尾。"),
            GeneralAuthoringIssueCodes.SourceOutOfBounds => Pick(text, "A mapping reads past the input end.", "映射讀取範圍超出輸入結尾。"),
            GeneralAuthoringIssueCodes.InputResourceMissing => Pick(text, "A mapping requires an inspected input.", "映射需要已檢查的輸入。"),
            _ => Pick(text, "The mapping cannot be admitted; review its diagnostic code.", "此映射無法通過檢查，請確認其診斷代碼。"),
        };
    }

    internal static string Mapping(int index, ShellTextResources text)
    {
        // The source card shows the same name; one owner keeps the two places from drifting apart.
        return new SourceCardTextResources(text.Language).Source(index);
    }

    private static string Location(CompositionIssueLocation location, ShellTextResources text,
        Func<string, string?>? locationName)
    {
        string[] ids = [.. new[] { location.SlotId, location.MappingId, location.OperationId, location.RegionId }
            .OfType<string>()];
        // An address space is internal; it names the place only when nothing else does.
        if (ids.Length == 0 && location.AddressSpaceId is { } space) { ids = [space]; }
        List<string> parts = [.. ids.Select(id => locationName?.Invoke(id) ?? id).Distinct(StringComparer.Ordinal)];
        if (location.SourceRange is { } source) { parts.Add(SourceRange(source, text)); }
        if (location.OutputRange is { } output) { parts.Add(Pick(text, "Output", "輸出") + " " + Range(output)); }
        return string.Join(" · ", parts);
    }

    internal static string SourceRange(ByteRange range, ShellTextResources text)
    {
        return Pick(text, "Source", "來源") + " " + Range(range);
    }

    internal static string Range(ByteRange range)
    {
        return FormattableString.Invariant($"[0x{range.Start:X}, 0x{range.EndExclusive:X})");
    }

    private static string Pick(ShellTextResources text, string english, string chinese)
    {
        return text.Language == ShellLanguage.ChineseTraditional ? chinese : english;
    }
}
