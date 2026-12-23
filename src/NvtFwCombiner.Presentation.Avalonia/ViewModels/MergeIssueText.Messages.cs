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

    internal static IssueMessage? CompilationMessage(CompositionIssue issue, string headline, ShellTextResources text)
    {
        // This card carries the default byte in its action, so it is formatted here and not looked up by key.
        if (issue.Code == CompositionPlanningIssueCodes.MergeFillDisabled && issue.Arguments is [{ } fill])
        {
            return new(headline, null, null, null, null, null,
                text.FormatInvariant("MergeFillByteDisabledAction", fill), issue.Code);
        }
        if (VendorFooterMessage(issue.Code, headline, text) is { } footer)
        {
            return footer;
        }

        string? key = AbMergeIssueText.Key(issue.Code);
        string? action = key is null ? null : text.Find(key + "Action");
        if (action is null)
        {
            key = issue.Code == "STANDARD_LDC_DP_TOO_SHORT" ? "StandardLdcDpTooShort"
                : headline == text.Get("MergeIssueInputError") ? "MergeIssueInputError"
                : headline == text.Get("MergeIssueInputWarning") ? "MergeIssueInputWarning" : null;
            action = key is null ? null : text.Get(key + "Action");
        }
        return action is null ? null : new(headline, null, null, null, null, null, action, issue.Code);
    }

    internal static IssueMessage FindingMessage(IssueMessage message, CompositionIssue issue,
        (string FileName, FirmwareInspectionSnapshot? Inspection)[] inputs,
        CompiledInputArtifactInspectionFinding[] findings, ShellTextResources text, string? selectedTopology,
        Func<string, (string FileName, FirmwareInspectionSnapshot? Inspection)?>? inputForSpace)
    {
        List<string> facts = [];
        List<string> places = [];
        foreach (CompiledInputArtifactInspectionFinding finding in findings)
        {
            (string fileName, FirmwareInspectionSnapshot? inspection) = inputs.FirstOrDefault(input =>
                input.Inspection?.AuthoringCompilationFindings.Contains(finding) == true);
            if (finding.Identity.SourceRange is not { } range || inspection?.Capture is not { } capture ||
                capture.FileStamp != inspection.FileStamp || range.Length != 1 || range.EndExclusive > capture.Bytes.Length)
            {
                continue;
            }
            byte value = capture.Bytes.Span[(int)range.Start];
            string? key = issue.Code switch
            {
                "firmware-config.chip-count-required" => "AbCountFacts",
                "AB_TP_TOPOLOGY_MISMATCH" or "AB_TP_TOPOLOGY_SELECTION_MISMATCH" => "AbPairCountFacts",
                "AB_FORMAT_MISMATCH" => "AbFormatFacts",
                _ => null,
            };
            if (key is null) { continue; }
            facts.Add(text.FormatInvariant("MergeIssueFileFacts", fileName, text.FormatInvariant(key, value)));
            places.Add(fileName + " · " + SourceRange(range, text));
        }
        if (issue.Code == "AB_TP_TOPOLOGY_SELECTION_MISMATCH" && selectedTopology is not null && facts.Count > 0)
        {
            facts.Add(text.FormatInvariant("AbSelectedTopologyFacts",
                text.FormatOutputNumber(IcNumberSelection.FromToken(selectedTopology))));
        }
        if (issue.Code == "STANDARD_LDC_DP_TOO_SHORT" && issue.Arguments is [{ } ic, { } end] &&
            issue.OperationId is { } space && inputForSpace?.Invoke(space) is { } dp &&
            dp.Inspection?.Capture is { } dpCapture && dpCapture.FileStamp == dp.Inspection.FileStamp)
        {
            facts.Add(text.FormatInvariant("StandardLdcDpFacts", ic, end, dpCapture.Bytes.Length));
            places.Add(dp.FileName);
        }
        return message with
        {
            ValuePrefix = facts.Count == 0 ? message.ValuePrefix : string.Join(Environment.NewLine, facts),
            LocationText = places.Count == 0 ? null : string.Join(Environment.NewLine, places),
        };
    }

    private static IssueMessage? OccurrenceMessage(CompositionIssueOccurrence[] members, string headline,
        ShellTextResources text, GeneralAuthoringAdmissionResult? general, Func<string, string?>? locationName, Func<string, string?>? fileName)
    {
        CompositionIssueOccurrence first = members[0];
        CompositionIssueDetail detail = first.Details.FirstOrDefault(static item =>
            item is not CompositionIssueBlockerDetail) ?? first.Details[0];
        string code = first.OccurrenceId.Cause.Code;
        // Input lengths do not explain an INX Footer refusal, but its file still has to be named.
        if (detail is CompositionIssueInputDetail && VendorFooterMessage(code, headline, text) is { } footer)
        {
            string files = string.Join(Environment.NewLine, members.Select(Place).Where(static place => place.Length > 0).Distinct());
            return footer with { LocationText = files.Length == 0 ? null : files };
        }
        string? key = detail switch
        {
            CompositionIssueGeneralDetail item => GeneralKey(item.Issue.Code),
            CompositionIssueNamingDetail => "MergeIssueOutputName",
            CompositionIssueSystemDetail => "MergeIssueSystemDiagnostic",
            CompositionIssueTpSvnDetail => "MergeIssueTpSvn",
            CompositionIssueInputDetail input when text.GetInputIssueHelp(code, first.Severity,
                input.Inspection?.DiagnosticEvidence, input.Inspection) is null =>
                first.Severity == CompositionIssueSeverity.Error ? "MergeIssueInputError" : "MergeIssueInputWarning",
            _ => null,
        };
        // This range error belongs to a later wording pass.
        if (key is null or "MappingTargetOutOfBounds") { return null; }
        if (detail is CompositionIssueSystemDetail system) { return SystemMessage(system.Diagnostic, text); }
        List<string> facts = [];
        List<string> places = [];
        foreach (CompositionIssueOccurrence member in members)
        {
            foreach (CompositionIssueDetail item in member.Details)
            {
                string? fact = item switch
                {
                    CompositionIssueGeneralDetail admission => GeneralFacts(admission.Issue, general, text, locationName),
                    CompositionIssueInputDetail input => InputFacts(input.Inspection, text),
                    CompositionIssueTpSvnDetail svn => SvnFacts(svn.Observation, text),
                    _ => null,
                };
                if (string.IsNullOrEmpty(fact)) { continue; }
                string place = Place(member);
                facts.Add(members.Length > 1 && place.Length > 0 ? text.FormatInvariant("MergeIssueFileFacts", place, fact) : fact);
                if (item is CompositionIssueInputDetail && place.Length > 0)
                {
                    places.Add(place);
                }
                if (item is CompositionIssueTpSvnDetail) { places.Add(place); }
            }
        }
        return new(headline, facts.Count == 0 ? null : string.Join(Environment.NewLine, facts), null, null,
            places.Count == 0 ? null : string.Join(Environment.NewLine, places), null,
            detail is CompositionIssueInputDetail inputDetail && InputAction(inputDetail.NextAction, text) is { Length: > 0 } action
                ? action : text.Get(key + "Action"), code);

        string Place(CompositionIssueOccurrence member)
        {
            return string.Join(" · ", member.Locations.Select(location =>
            {
                string? file = location.SlotId is { } slot ? fileName?.Invoke(slot) : null;
                return file is null ? Location(location, text, locationName)
                    : file + (location.SourceRange is { } source
                        ? " · " + SourceRange(source, text) : string.Empty);
            }));
        }
    }

    private static string? GeneralFacts(GeneralAuthoringAdmissionIssue issue, GeneralAuthoringAdmissionResult? admission,
        ShellTextResources text, Func<string, string?>? locationName)
    {
        string Names(IEnumerable<string> ids)
        {
            return string.Join(" · ", ids.Select(id => locationName?.Invoke(id) ?? id));
        }
        if (issue.Intersection is { } intersection)
        {
            return text.FormatInvariant("MappingIntersectionFacts", Names(issue.MappingIds), AuthoringByteRangeCodec.FormatHalfOpenRange(intersection));
        }
        if (admission is null) { return null; }
        GeneralResourceLimits? limits = admission.EffectiveLimits;
        GeneralMappingDraftRow? row = admission.Draft.Rows.FirstOrDefault(candidate => issue.MappingIds.Contains(candidate.MappingId));
        GeneralInputResource? resource = admission.InputResources.FirstOrDefault(input => input.SlotId == issue.SlotId);
        string name = row is null ? Names(issue.MappingIds) : Names([row.MappingId]) + " · " + Path.GetFileName(row.Source.Reference);
        string? fact = issue.Code switch
        {
            GeneralAuthoringIssueCodes.MappingCountExceeded when limits is not null =>
                text.FormatInvariant("MappingCountFacts", admission.Draft.Rows.Count, limits.MaximumMappingCount),
            GeneralAuthoringIssueCodes.TotalWriteBytesExceeded or GeneralAuthoringIssueCodes.TotalWriteBytesOverflow when limits is not null =>
                text.FormatInvariant("MappingTotalWriteFacts", admission.Draft.Rows.Sum(static mapping => (decimal)mapping.TargetRange.Length), limits.MaximumTotalWriteBytes),
            GeneralAuthoringIssueCodes.FileSizeExceeded when resource is not null && limits is not null =>
                text.FormatInvariant("MappingFileSizeFacts", resource.LengthBytes, limits.MaximumFileBytes),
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

    private static IssueMessage SystemMessage(ActionableSystemDiagnostic diagnostic, ShellTextResources text)
    {
        string localized = text.FindSystemDiagnosticMessage(diagnostic, forBuildStatus: true) ?? text.Get("MergeIssueSystemDiagnostic");
        // The shared localized diagnostic holds a problem sentence followed by its remedy, on one or two lines.
        int end = localized.IndexOf(text.UseOriginalEnglishText ? '.' : '。', StringComparison.Ordinal);
        return end < 0 || end + 1 == localized.Length
            ? new(localized, null, null, null, null, null, text.Get("MergeIssueSystemDiagnosticAction"), diagnostic.Code)
            : new(localized[..(end + 1)], null, null, null, null, null, localized[(end + 1)..].Trim(), diagnostic.Code);
    }
}
