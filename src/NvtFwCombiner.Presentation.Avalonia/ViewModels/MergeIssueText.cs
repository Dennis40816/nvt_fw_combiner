// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized sentences and coordinate labels from unchanged typed owner details.</summary>
internal static partial class MergeIssueText
{
    internal static IssueListItem Format(string key, PreCompilationRefusal refusal, IReadOnlyList<DiagnosticInput> inputs,
        ShellTextResources text, Func<string, string?> locationName, string? selectedIc, string? selectedTopology,
        Func<string, (string FileName, FirmwareInspectionSnapshot? Inspection)?>? inputForSpace)
    {
        CompositionIssue issue = refusal.Issue;
        string? input = issue.OperationId is { } id ? locationName(id) : null;
        IEnumerable<string> affected = refusal.AffectedSlotIds?.Select(locationName).OfType<string>()
            ?? (input is null ? [] : [input]);
        // The finding's operation can name the other TP. Its slot names the file.
        IssueMessage message = CompilationMessage(refusal, inputs, text, input, selectedIc);
        return new(key, issue.Severity == CompositionIssueSeverity.Error ? IssueListSeverity.Error : IssueListSeverity.Warning,
            message.Headline, affected.Concat(refusal.Findings.Where(static item => item.Finding.Identity.SourceRange is not null)
                .Select(item => Location(item.Finding.ToLocation(item.Finding.Identity.SlotId), text, locationName)))
                .Distinct(StringComparer.Ordinal), 1, [issue.Code])
        {
            Message = FindingMessage(message, refusal, text, selectedTopology, inputForSpace),
        };
    }

    internal static IssueListItem Format(string key, CompiledInputArtifactInspectionFinding finding,
        ShellTextResources text, Func<string, string?> locationName)
    {
        IssueMessage message = InputMessage(finding.Identity.IssueCode, finding.Severity, text, locationName(finding.Identity.SlotId),
            finding.NextAction, finding.DiagnosticEvidence);
        return new(key, finding.Severity == CompositionIssueSeverity.Error ? IssueListSeverity.Error : IssueListSeverity.Warning,
            message.Headline, [Location(finding.ToLocation(), text, locationName)], 1,
            [message.Code, message.ValueSentence is null ? message.Action : message.ValueSentence + Environment.NewLine + message.Action])
        {
            Message = message,
        };
    }

    internal static IssueListItem Format(string key, CompositionIssueOccurrence[] members,
        ShellTextResources text, Func<string, string?>? locationName, GeneralAuthoringAdmissionResult? general = null,
        Func<string, string?>? fileName = null, string? selectedIc = null)
    {
        CompositionIssueOccurrence first = members[0];
        string[] chips = LocationChips(members, text, locationName);
        IssueListSeverity severity = first.Severity switch
        {
            CompositionIssueSeverity.Error => IssueListSeverity.Error,
            CompositionIssueSeverity.Warning => IssueListSeverity.Warning,
            _ => throw new ArgumentOutOfRangeException(nameof(members)),
        };
        List<string> details = [first.OccurrenceId.Cause.Code];
        List<string> facts = [];
        IssueMessage? message = null;
        foreach (CompositionIssueOccurrence member in members)
        {
            IssueMessage current = OccurrenceMessage(member, text, locationName, fileName, general, selectedIc);
            message ??= current;
            if (members.Length > 1)
            {
                details.AddRange(LocationChips([member], text, locationName ?? (static id => id)));
                if (current.FactLine is { Length: > 0 } fact) { facts.Add(fact); }
            }
            foreach (CompositionIssueInputDetail input in member.Details.OfType<CompositionIssueInputDetail>())
            {
                string technical = PlannedOutputs(input, member, text) + (members.Length == 1 ? current.ValueSentence : null);
                if (technical.Length > 0) { details.Add(technical.TrimEnd()); }
            }
        }
        if (facts.Count > 0)
        {
            details.AddRange(facts);
            message = message! with { ValuePrefix = string.Join(Environment.NewLine, facts), LocationText = null };
        }
        return new(key, severity, message!.Headline, chips, members.Length, details) { Message = message };
    }

    private static string[] LocationChips(IEnumerable<CompositionIssueOccurrence> members,
        ShellTextResources text, Func<string, string?>? locationName)
    {
        return [.. members.SelectMany(static occurrence => occurrence.Locations)
            .Select(location => Location(location, text, locationName))
            .Where(static chip => chip.Length > 0).Distinct(StringComparer.Ordinal)];
    }

    private static IssueMessage InputMessage(string code, string severity, ShellTextResources text, string? input,
        CompiledInputArtifactInspectionNextAction nextAction, InputDiagnosticEvidence? evidence,
        CompiledInputArtifactInspectionResult? inspection = null)
    {
        bool error = severity == CompositionIssueSeverity.Error;
        string key = error ? "MergeIssueInputError" : "MergeIssueInputWarning";
        long? actual = inspection?.ActualLength ?? evidence?.ActualLength;
        long? required = inspection?.RequiredEndExclusive ?? evidence?.RequiredEndExclusive;
        (string Title, string Detail)? help = text.GetInputIssueHelp(code, severity,
            inspection is not null && code == CompositionIssueCodes.InputSourceViewIncomplete ? null : evidence, inspection);
        string headline = help?.Title ?? (error && actual < required ? text.Get("InputIssueTooShort")
            : text.Format(key, input ?? text.Get("InputWord")));
        string? facts = null;
        string action = help?.Detail ?? InputAction(nextAction, text);
        // Input help stores the action on the last line. The file and source range already identify the address space here.
        string[] lines = action.Split('\n');
        if (lines.Length > 1)
        {
            facts = evidence is { RepeatedByte: { } value, SourceRange: { } range }
                ? text.FormatInvariant("InputIssueUniformValueFacts", value, SourceRange(range, text))
                : lines[0].TrimEnd();
            action = lines[^1];
        }
        if ((help is null || (inspection is null && code == CompositionIssueCodes.InputSourceViewIncomplete)) &&
            actual is not null && required is not null)
        {
            facts = inspection is null ? text.FormatInvariant("MergeIssueInputFacts", actual, required) : InputFacts(inspection, text);
        }
        return new(headline, facts, null, null, null, null, action.Length > 0 ? action : text.Get(key + "Action"), code);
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
                    AuthoringByteRangeCodec.FormatHalfOpenRange(write.OutputRange.Range) + Environment.NewLine));
    }

    private static string InputFacts(CompiledInputArtifactInspectionResult inspection, ShellTextResources text)
    {
        string facts = text.FormatInvariant("MergeIssueInputFacts", inspection.ActualLength, inspection.RequiredEndExclusive);
        return inspection.IgnoredTrailingRange is { } ignored
            ? facts + " " + text.FormatInvariant("MergeIssueIgnoredFacts", AuthoringByteRangeCodec.FormatHalfOpenRange(ignored)) : facts;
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
        return text.Get(GeneralKey(code));
    }

    private static string GeneralKey(string code)
    {
        return code switch
        {
            GeneralAuthoringIssueCodes.TargetIntersection => "MappingTargetIntersection",
            GeneralAuthoringIssueCodes.TargetOutOfBounds => "MappingTargetOutOfBounds",
            GeneralAuthoringIssueCodes.SourceOutOfBounds => "MappingSourceOutOfBounds",
            GeneralAuthoringIssueCodes.InputResourceMissing => "MappingInputResourceMissing",
            GeneralAuthoringIssueCodes.MappingCountExceeded => "MappingCountExceeded",
            GeneralAuthoringIssueCodes.TotalWriteBytesExceeded or
                GeneralAuthoringIssueCodes.TotalWriteBytesOverflow => "MappingTotalWriteExceeded",
            GeneralAuthoringIssueCodes.FileSizeExceeded => "MappingFileSizeExceeded",
            GeneralAuthoringIssueCodes.TrustedParentSlotMissing => "MappingSlotMissing",
            GeneralAuthoringIssueCodes.InputResourceDuplicate => "MappingInputDuplicate",
            GeneralAuthoringIssueCodes.SlotLengthRejected => "MappingSlotLengthRejected",
            GeneralAuthoringIssueCodes.EffectiveLimitsEmpty => "MappingLimitsEmpty",
            _ => "MergeIssueMappingRefused",
        };
    }

    internal static string Mapping(int index, ShellTextResources text)
    {
        // The source card shows the same name; one owner keeps the two places from drifting apart.
        return new SourceCardTextResources(text.Language).Source(index);
    }

    private static string Location(CompositionIssueLocation location, ShellTextResources text,
        Func<string, string?>? locationName, Func<string, string?>? fileName = null)
    {
        if ((location.SlotId ?? location.AddressSpaceId) is { } slot && fileName?.Invoke(slot) is { } file)
        {
            // A CtrlRAM AB range is bank-local, so the bank is part of the place.
            string? bank = location.RegionId switch
            {
                "a-bank" => text.Format("OutputLayoutBankName", 'A'),
                "b-bank" => text.Format("OutputLayoutBankName", 'B'),
                _ => null,
            };
            return string.Join(" · ", new[] { file, bank, location.SourceRange is { } range ? SourceRange(range, text) : null }
                .OfType<string>());
        }
        string[] ids = [.. new[] { location.SlotId, location.MappingId, location.OperationId, location.RegionId }
            .OfType<string>()];
        // Output ranges already carry their localized label below.
        if (ids.Length == 0 && location.OutputRange is null && location.AddressSpaceId is { } space) { ids = [space]; }
        List<string> parts = [.. ids.Select(id => locationName?.Invoke(id)).OfType<string>().Distinct(StringComparer.Ordinal)];
        if (location.SourceRange is { } source) { parts.Add(SourceRange(source, text)); }
        if (location.OutputRange is { } output) { parts.Add(text.Get("OutputLabel") + " " + AuthoringByteRangeCodec.FormatHalfOpenRange(output)); }
        return string.Join(" · ", parts);
    }

    internal static string SourceRange(ByteRange range, ShellTextResources text)
    {
        return text.Get("MemorySourceLabel") + " " + AuthoringByteRangeCodec.FormatHalfOpenRange(range);
    }
}
