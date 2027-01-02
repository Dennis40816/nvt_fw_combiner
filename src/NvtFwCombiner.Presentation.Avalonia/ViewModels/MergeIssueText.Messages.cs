// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static partial class MergeIssueText
{
    // An INX Footer refusal states its own reason and remedy.
    private static IssueMessage? VendorFooterMessage(string code, string headline, ShellTextResources text)
    {
        return ShellTextResources.VendorFooterIssueKey(code) is { } footer
            ? new(headline, text.Get(footer + "Facts"), null, null, null, null, text.Get(footer + "Detail"), code)
            : null;
    }

    private static IssueMessage CompilationMessage(PreCompilationRefusal refusal, IReadOnlyList<DiagnosticInput> inputs,
        ShellTextResources text, string? input, string? selectedIc)
    {
        CompositionIssue issue = refusal.Issue;
        IssueMessage? inputMessage = refusal.IsInputRefusal ? InputMessage(issue.Code, issue.Severity, text, input,
            CompiledInputArtifactInspectionNextAction.None, null) : null;
        string headline = AuthoringIssueText.FindPublished(text.Language, issue) ??
            inputMessage?.Headline ?? AbMergeIssueText.Sentence(issue.Code, text.Language);
        if (issue.Code == CompositionPlanningIssueCodes.MergeFillDisabled && issue.Arguments is [{ } fill])
        {
            return new(headline, null, null, null, null, null,
                text.FormatInvariant("MergeFillByteDisabledAction", fill), issue.Code);
        }
        if (VendorFooterMessage(issue.Code, headline, text) is { } footer) { return footer; }

        string? key = issue.Code == CompositionIssueCodes.StandardLdcDpTooShort ? "StandardLdcDpTooShort" : AbMergeIssueText.Key(issue.Code);
        string action = inputMessage?.Action ?? (key is null ? null : text.Find(key + "Action")) ??
            text.Get(issue.Severity == CompositionIssueSeverity.Error ? "MergeIssueInputErrorAction" : "MergeIssueInputWarningAction");
        bool namesIc = key is "AbFormatMapUnavailable" or "AbFormatRouteUnavailable" or "AbFormatNotDeclared" or "AbFormatFeatureDisabled"
            && !string.IsNullOrWhiteSpace(selectedIc);
        List<string> files = [];
        foreach (DiagnosticInput source in inputs)
        {
            if (source.Inspection is not { } inspection) { continue; }
            bool include = key switch
            {
                "AbFormatMapUnavailable" or "AbFormatRouteUnavailable" or "AbFormatRouteMismatch" or "AbTpSourceGeometryInvalid" =>
                    source.SlotId is CompositionAddressSpaceIds.TpAInput or CompositionAddressSpaceIds.TpBInput,
                "AbFormatInputInvalid" => true,
                null => source.SlotId == issue.OperationId ||
                    (refusal.AffectedSlotIds?.Contains(source.SlotId) ?? inspection.AuthoringCompilationIssues.Contains(issue)),
                _ => false,
            };
            if (include) { files.Add(source.FileName); }
        }
        // One value alone carries its label. Several values on one line are read as they are.
        string? facts = namesIc
            ? files.Count == 0 ? text.Format("ReportContextFacts", selectedIc) : string.Join(" · ", [text.Get("IcLabel") + " " + selectedIc, .. files])
            : files.Count > 1 ? string.Join(" · ", files) : text.FileFact(files.SingleOrDefault()) ?? inputMessage?.ValuePrefix;
        return new(headline, facts, null, null, null, null, action, issue.Code);
    }

    private static IssueMessage FindingMessage(IssueMessage message, PreCompilationRefusal refusal, ShellTextResources text,
        string? selectedTopology, Func<string, (string FileName, FirmwareInspectionSnapshot? Inspection)?>? inputForSpace)
    {
        CompositionIssue issue = refusal.Issue;
        List<string> facts = [];
        List<string> places = [];
        foreach ((DiagnosticInput input, CompiledInputArtifactInspectionFinding finding) in refusal.Findings)
        {
            (string fileName, FirmwareInspectionSnapshot? inspection) = (input.FileName, input.Inspection);
            if (finding.Identity.SourceRange is not { } range || inspection?.Capture is not { } capture ||
                capture.FileStamp != inspection.FileStamp || range.Length != 1 || range.EndExclusive > capture.Bytes.Length)
            {
                continue;
            }
            byte value = capture.Bytes.Span[(int)range.Start];
            string? key = issue.Code switch
            {
                InputArtifactInspectionIssueCodes.TpChipCountRequired => "AbCountFacts",
                CompositionPlanningIssueCodes.AbTpTopologyMismatch or CompositionPlanningIssueCodes.AbTpTopologySelectionMismatch => "AbPairCountFacts",
                CompositionPlanningIssueCodes.AbFormatMismatch => "AbFormatFacts",
                _ => null,
            };
            if (key is null) { continue; }
            facts.Add(text.FormatInvariant("MergeIssueFileFacts", fileName, text.FormatInvariant(key, value)));
            places.Add(fileName + " · " + SourceRange(range, text));
        }
        if (issue.Code == CompositionPlanningIssueCodes.AbTpTopologySelectionMismatch && selectedTopology is not null && facts.Count > 0)
        {
            facts.Add(text.FormatInvariant("AbSelectedTopologyFacts",
                text.FormatOutputNumber(IcNumberSelection.FromToken(selectedTopology))));
        }
        if (issue.Code == CompositionIssueCodes.StandardLdcDpTooShort && issue.Arguments is [{ } ic, { } end] &&
            issue.OperationId is { } space && inputForSpace?.Invoke(space) is { } dp &&
            dp.Inspection?.Capture is { } dpCapture && dpCapture.FileStamp == dp.Inspection.FileStamp)
        {
            facts.Add(text.FormatInvariant("StandardLdcDpFacts", ic, end, dpCapture.Bytes.Length));
            places.Add(text.Format("MergeIssueFileFacts", text.FileLabel, dp.FileName));
        }
        return message with
        {
            ValuePrefix = facts.Count == 0 ? message.ValuePrefix : string.Join(Environment.NewLine, facts),
            LocationText = places.Count == 0 ? null : string.Join(Environment.NewLine, places),
        };
    }

    internal static IssueMessage OccurrenceMessage(CompositionIssueOccurrence occurrence, ShellTextResources text,
        Func<string, string?>? locationName, Func<string, string?>? fileName,
        GeneralAuthoringAdmissionResult? general = null, string? selectedIc = null)
    {
        IssueMessage message = UnlabeledMessage(occurrence, text, locationName, fileName, general, selectedIc);
        // A file name alone takes its label. A line that joins it with other facts does not.
        bool loneFile = message is { LocationText: not null, ValueSentence: null, ValuePrefix: null } &&
            occurrence.Locations.Any(location => (location.SlotId ?? location.AddressSpaceId) is { } slot &&
                fileName?.Invoke(slot) == message.LocationText);
        return loneFile ? message with { LocationText = text.FileFact(message.LocationText) } : message;
    }

    private static IssueMessage UnlabeledMessage(CompositionIssueOccurrence occurrence, ShellTextResources text,
        Func<string, string?>? locationName, Func<string, string?>? fileName,
        GeneralAuthoringAdmissionResult? general, string? selectedIc)
    {
        CompositionIssueDetail detail = occurrence.Details.FirstOrDefault(static item =>
            item is not CompositionIssueBlockerDetail) ?? occurrence.Details[0];
        string code = occurrence.OccurrenceId.Cause.Code;
        if (detail is CompositionIssueSystemDetail system) { return SystemMessage(system.Diagnostic, text); }
        if (detail is CompositionIssueSelectedFileDetail selected)
        {
            return new(text.FormatGeneralSelectedFileWarning(selected.Issue), null, null, null,
                selected.Issue.Arguments[1], null, text.Get("SelectedFileAction"), code);
        }
        if (detail is CompositionIssueGeneralDetail admission)
        {
            string key = GeneralKey(admission.Issue.Code);
            return new(text.Get(key), GeneralFacts(admission.Issue, general, text, locationName, selectedIc),
                null, null, null, null, text.Get(key + "Action"), code);
        }

        string place = string.Join(" · ", occurrence.Locations.Select(location => Location(location, text, locationName, fileName))
            .Where(static part => part.Length > 0).Distinct());
        string? locationText = place.Length == 0 ? null : place;
        // The naming reference carries the field even when the occurrence navigates to the input.
        string[] fields = [.. occurrence.References.Where(static reference =>
            reference.Detail is CompositionIssueNamingDetail naming && reference.Cause.SubjectId.Length > 0 &&
            reference.Cause.SubjectId != naming.Issue.OperationId).Select(static reference => reference.Cause.SubjectId)];
        string? field = fields.Length == 0 ? null : text.Format("MergeIssueOutputNameFacts", string.Join(" · ", fields));
        switch (detail)
        {
            case CompositionIssueInputDetail input:
                IssueMessage message = InputMessage(code, occurrence.Severity, text, locationName?.Invoke(occurrence.OccurrenceId.Cause.SubjectId),
                    input.NextAction, input.Inspection?.DiagnosticEvidence, input.Inspection);
                return message with { LocationText = locationText, ValuePrefix = field ?? message.ValuePrefix };
            case CompositionIssueNamingDetail:
                return new(text.Get("MergeIssueOutputName"), field, null, null, locationText, null,
                    text.Get("MergeIssueOutputNameAction"), code);
            case CompositionIssueTpSvnDetail svn:
                return new(SvnHeadline(svn.Observation, text), SvnFacts(svn.Observation, text), null, null, locationText, null,
                    text.Get("MergeIssueTpSvnAction"), code);
            case CompositionIssueBlockerDetail blocker:
                string[] lines = text.FormatCapabilityActionBlocker(blocker.Blocker).Split('\n', 2);
                return new(lines[0].TrimEnd(), null, null, null, locationText, null, lines[1], code);
            default:
                throw new ArgumentOutOfRangeException(nameof(occurrence));
        }
    }

    internal static IssueMessage GeneralBlocker(GeneralAuthoringAdmissionResult admission,
        ShellTextResources text, Func<string, string?> locationName, string? selectedIc = null)
    {
        GeneralAuthoringAdmissionIssue issue = admission.Issues[0];
        string key = GeneralKey(issue.Code);
        string? Source(string id)
        {
            string? label = locationName(id);
            string? file = Path.GetFileName(admission.Draft.Rows.FirstOrDefault(row => row.MappingId == id)?.SourceReference);
            return label is null ? file : file is null ? label : $"{label} · {file}";
        }
        string Facts(GeneralAuthoringAdmissionIssue item)
        {
            return GeneralFacts(item, admission, text, item.Intersection is null ? locationName : Source, selectedIc)
                ?? string.Join(" · ", item.MappingIds.Select(Source).OfType<string>());
        }
        string detail = string.Join(Environment.NewLine, admission.Issues.Skip(1)
            .Select(other => $"{text.Get(GeneralKey(other.Code))} {Facts(other)}"));
        return new(text.Get(key), Facts(issue), null, null, null, null, text.Get(key + "Action"), issue.Code) { Detail = detail };
    }

    private static string? GeneralFacts(GeneralAuthoringAdmissionIssue issue, GeneralAuthoringAdmissionResult? admission,
        ShellTextResources text, Func<string, string?>? locationName, string? selectedIc)
    {
        string Names(IEnumerable<string> ids)
        {
            return string.Join(" · ", ids.Select(id => locationName?.Invoke(id)).OfType<string>());
        }
        if (issue.Intersection is { } intersection)
        {
            return text.FormatInvariant("MappingIntersectionFacts", Names(issue.MappingIds), AuthoringByteRangeCodec.FormatHalfOpenRange(intersection));
        }
        if (admission is null) { return null; }
        GeneralResourceLimits? limits = admission.EffectiveLimits;
        GeneralMappingDraftRow? row = admission.Draft.Rows.FirstOrDefault(candidate =>
            issue.MappingIds.Contains(candidate.MappingId) || candidate.MappingId == issue.SlotId);
        GeneralInputResource? resource = admission.InputResources.FirstOrDefault(input => input.SlotId == issue.SlotId);
        string name = row is null ? Names(issue.MappingIds) : string.Join(" · ",
            new[] { locationName?.Invoke(row.MappingId), Path.GetFileName(row.SourceReference) }.OfType<string>());
        if (issue.Code == GeneralAuthoringIssueCodes.EffectiveLimitsEmpty)
        {
            return selectedIc is null ? null : text.Format("ReportContextFacts", selectedIc);
        }
        if (row is not null)
        {
            if (issue.Code is GeneralAuthoringIssueCodes.InputResourceMissing or GeneralAuthoringIssueCodes.InputResourceDuplicate) { return name; }
            if (GeneralKey(issue.Code) is "MappingTargetOutOfBounds" or "MergeIssueMappingRefused")
            {
                return name + " · " + text.Get("OutputLabel") + " " + AuthoringByteRangeCodec.FormatHalfOpenRange(row.TargetRange);
            }
        }
        string? fact = issue.Code switch
        {
            GeneralAuthoringIssueCodes.MappingCountExceeded when limits is not null =>
                text.FormatInvariant("MappingCountFacts", admission.Draft.Rows.Count, limits.MaximumMappingCount),
            GeneralAuthoringIssueCodes.TotalWriteBytesExceeded or GeneralAuthoringIssueCodes.TotalWriteBytesOverflow when limits is not null =>
                text.FormatInvariant("MappingTotalWriteFacts", admission.Draft.Rows.Sum(static mapping => (decimal)mapping.TargetRange.Length), limits.MaximumTotalWriteBytes),
            GeneralAuthoringIssueCodes.FileSizeExceeded when resource is not null && limits is not null =>
                text.FormatInvariant("MappingFileSizeFacts", resource.LengthBytes, limits.MaximumFileBytes),
            GeneralAuthoringIssueCodes.TargetOutOfBounds when row is not null =>
                AuthoringByteRangeCodec.FormatHalfOpenRange(row.TargetRange),
            GeneralAuthoringIssueCodes.SourceOutOfBounds when row is not null && resource is not null =>
                text.FormatInvariant("MappingSourceFacts", AuthoringByteRangeCodec.FormatHalfOpenRange(row.SourceRange), resource.LengthBytes),
            GeneralAuthoringIssueCodes.TrustedParentSlotMissing when limits is not null =>
                text.FormatInvariant("MappingSlotMissingFacts", name, limits.SlotLimits.Count == 0
                    ? text.Get("MappingNoSlots") : Names(limits.SlotLimits.Select(static slot => slot.SlotId))),
            GeneralAuthoringIssueCodes.SlotLengthRejected when resource is not null && limits is not null &&
                limits.TryGetSlot(resource.SlotId, out GeneralSlotLengthLimits? slot) =>
                text.FormatInvariant("MappingSlotLengthFacts", resource.LengthBytes, slot!.AllowedLengths.Count > 0
                    ? text.FormatInvariant("MappingSlotAllowedFacts", string.Join(", ", slot.AllowedLengths.Select(static length => length.ToString("N0", CultureInfo.InvariantCulture))))
                    : text.FormatInvariant("MappingSlotIntervalFacts", slot.MinimumBytes, slot.MaximumBytes)),
            _ => null,
        };
        return fact is null || row is null || issue.Code == GeneralAuthoringIssueCodes.TrustedParentSlotMissing
            ? fact : text.FormatInvariant("MergeIssueFileFacts", name, fact);
    }

    private static string SvnHeadline(TpSvnObservation observation, ShellTextResources text)
    {
        return text.Get(observation.Anomaly switch
        {
            TpSvnAnomaly.NotStamped => "MergeIssueTpSvnNotStamped",
            TpSvnAnomaly.UndefinedFlagBits => "MergeIssueTpSvnUndefinedFlags",
            TpSvnAnomaly.None => "MergeIssueTpSvn",
            _ => "MergeIssueTpSvn",
        });
    }

    private static string SvnFacts(TpSvnObservation observation, ShellTextResources text)
    {
        return observation.Anomaly == TpSvnAnomaly.NotStamped
            ? text.Get("MergeIssueTpSvnNotStampedFacts")
            : text.FormatInvariant("MergeIssueTpSvnFlagsFacts", observation.FlagByte, observation.UndefinedFlagBits);
    }

    internal static IssueMessage SystemMessage(ActionableSystemDiagnostic diagnostic, ShellTextResources text)
    {
        string localized = text.FindSystemDiagnosticMessage(diagnostic, forBuildStatus: true) ?? text.Get("MergeIssueSystemDiagnostic");
        // The shared localized diagnostic holds a problem sentence followed by its remedy, on one or two lines.
        int end = localized.IndexOf(text.UseOriginalEnglishText ? '.' : '。', StringComparison.Ordinal);
        return end < 0 || end + 1 == localized.Length
            ? new(localized, null, null, null, null, null, text.Get("MergeIssueSystemDiagnosticAction"), diagnostic.Code)
            : new(localized[..(end + 1)], null, null, null, null, null, localized[(end + 1)..].Trim(), diagnostic.Code);
    }
}
