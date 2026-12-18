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
        bool inputRefusal = false, IEnumerable<CompositionIssueLocation>? locations = null)
    {
        string? input = issue.OperationId is { } id ? locationName(id) : null;
        return new(key, issue.Severity == CompositionIssueSeverity.Error ? IssueListSeverity.Error : IssueListSeverity.Warning,
            AuthoringIssueText.FindPublished(text.Language, issue) ?? (inputRefusal
                ? text.GetInputIssueHelp(issue.Code, issue.Severity)?.Title ?? UnnamedInputSentence(issue.Severity, text)
                : AbMergeIssueText.Sentence(issue.Code, text.Language)),
            (affectedInputs ?? (input is null ? [] : [input])).Concat(
                (locations ?? []).Where(static location => location.SourceRange is not null)
                    .Select(location => Location(location, text, locationName))).Distinct(StringComparer.Ordinal), 1, [issue.Code]);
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
            CompositionIssueNamingDetail => text.Get("MergeIssueOutputName"),
            CompositionIssueSystemDetail => text.Get("MergeIssueSystemDiagnostic"),
            CompositionIssueTpSvnDetail => text.Get("MergeIssueTpSvn"),
            _ => throw new ArgumentOutOfRangeException(nameof(occurrence)),
        };
    }

    private static string UnnamedInputSentence(string severity, ShellTextResources text)
    {
        return severity == CompositionIssueSeverity.Error
            ? text.Get("MergeIssueInputError")
            : text.Get("MergeIssueInputWarning");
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
                    text.Get("MergeIssueOperation") + write.OperationId + " · " +
                    text.Get("MergeIssuePlannedOutput") + write.OutputRange.AddressSpaceId + " " +
                    Range(write.OutputRange.Range) + Environment.NewLine));
    }

    private static string InputFacts(CompiledInputArtifactInspectionResult? inspection, ShellTextResources text)
    {
        return inspection is null ? string.Empty : text.FormatInvariant("MergeIssueInputFacts", inspection.ActualLength, inspection.RequiredEndExclusive);
    }

    private static string InputAction(CompiledInputArtifactInspectionNextAction action, ShellTextResources text)
    {
        return action switch
        {
            CompiledInputArtifactInspectionNextAction.None => string.Empty,
            CompiledInputArtifactInspectionNextAction.SelectReadableInput => text.Get("InputActionSelectReadableInput"),
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput => text.Get("InputActionSelectCompatibleInput"),
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes => text.Get("InputActionReviewIgnoredTrailingBytes"),
            CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength => text.Get("InputActionReviewUnexpectedOuterLength"),
            CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion => text.AbUnknownVersionWarning,
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    internal static string GeneralSentence(string code, ShellTextResources text)
    {
        return code switch
        {
            GeneralAuthoringIssueCodes.TargetIntersection => text.Get("MappingTargetIntersection"),
            GeneralAuthoringIssueCodes.TargetOutOfBounds => text.Get("MappingTargetOutOfBounds"),
            GeneralAuthoringIssueCodes.SourceOutOfBounds => text.Get("MappingSourceOutOfBounds"),
            GeneralAuthoringIssueCodes.InputResourceMissing => text.Get("MappingInputResourceMissing"),
            GeneralAuthoringIssueCodes.MappingCountExceeded => text.Get("MappingCountExceeded"),
            GeneralAuthoringIssueCodes.TotalWriteBytesExceeded or
                GeneralAuthoringIssueCodes.TotalWriteBytesOverflow => text.Get("MappingTotalWriteExceeded"),
            GeneralAuthoringIssueCodes.FileSizeExceeded => text.Get("MappingFileSizeExceeded"),
            GeneralAuthoringIssueCodes.TrustedParentSlotMissing => text.Get("MappingSlotMissing"),
            GeneralAuthoringIssueCodes.InputResourceDuplicate => text.Get("MappingInputDuplicate"),
            GeneralAuthoringIssueCodes.SlotLengthRejected => text.Get("MappingSlotLengthRejected"),
            GeneralAuthoringIssueCodes.EffectiveLimitsEmpty => text.Get("MappingLimitsEmpty"),
            _ => text.Get("MergeIssueMappingRefused"),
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
        if (location.OutputRange is { } output) { parts.Add(text.Get("OutputLabel") + " " + Range(output)); }
        return string.Join(" · ", parts);
    }

    internal static string SourceRange(ByteRange range, ShellTextResources text)
    {
        return text.Get("MemorySourceLabel") + " " + Range(range);
    }

    internal static string Range(ByteRange range)
    {
        return FormattableString.Invariant($"[0x{range.Start:X}, 0x{range.EndExclusive:X})");
    }
}
