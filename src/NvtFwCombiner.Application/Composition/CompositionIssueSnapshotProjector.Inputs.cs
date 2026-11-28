// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Application.Composition;

public static partial class CompositionIssueSnapshotProjector
{
    private static void AddInputs(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        Dictionary<CompositionIssueCauseRef, CompositionIssuePendingReason> pending,
        CompositionIssueSnapshotIdentity identity,
        IReadOnlyList<AuthoringInputSlotStatus> inputSlots)
    {
        foreach (AuthoringInputSlotStatus slot in inputSlots)
        {
            if (slot.WorkflowId != identity.WorkflowId || slot.RouteId != identity.RouteId ||
                slot.AuthoringRevision != identity.Revision || slot.ResolutionToken != identity.Publication)
            {
                throw new ArgumentException("Input issue results must match the snapshot scope.", nameof(inputSlots));
            }
            if (slot.InspectionLifecycle == AuthoringSlotLifecycle.Checking)
            {
                CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability,
                    CapabilityActionReadinessIssueCodes.InputPending, slot.SlotId,
                    CapabilityReadinessDimension.Input.ToString());
                pending[cause] = new CompositionIssuePendingReason(CompositionIssuePendingKind.InspectionRunning, cause,
                    NavigationTarget: new CompositionIssueSlotTarget(slot.SlotId));
            }
            foreach (SlotFinding finding in ReadCurrentSlotFindings(slot))
            {
                CompositionIssueCauseRef reference = new(CompositionIssueSource.Input, finding.Cause.Code, slot.SlotId);
                Add(occurrences, identity, finding.Cause, reference, finding.Severity, finding.Detail,
                    finding.Locations, new CompositionIssueSlotTarget(slot.SlotId));
            }
        }
    }

    private static SlotFinding[] ReadCurrentSlotFindings(AuthoringInputSlotStatus slot)
    {
        CompiledInputArtifactInspectionResult? inspection = slot.Inspection;
        CompiledInputArtifactInspectionFinding? summary = inspection is { Severity: not CompiledInputArtifactInspectionSeverity.Valid }
            ? slot.InspectionFindings.FirstOrDefault(finding => finding.MatchesSummary(inspection))
            : null;
        CompiledInputArtifactInspectionResult? retained = inspection is null || summary is null ? null : inspection with
        {
            ExpectedOuterLengths = Array.AsReadOnly([.. inspection.ExpectedOuterLengths]),
        };
        List<SlotFinding> findings = [];
        foreach (CompiledInputArtifactInspectionFinding finding in slot.InspectionFindings)
        {
            bool isSummary = ReferenceEquals(finding, summary);
            string? operationId = finding.Issue?.OperationId ?? (isSummary ? inspection!.IssueOperationId : null);
            List<CompositionIssueLocation> locations = [];
            if (finding.Identity.SourceRange is { } source)
            {
                locations.Add(new CompositionIssueLocation(finding.DiagnosticEvidence?.AddressSpaceId ?? finding.Identity.AddressSpaceId,
                    slot.SlotId, operationId: operationId, sourceRange: source));
            }
            if (isSummary && inspection!.IgnoredTrailingRange is { } trailing)
            {
                locations.Add(new CompositionIssueLocation(slot.AddressSpaceId, slot.SlotId,
                    operationId: operationId, sourceRange: trailing));
            }
            if (locations.Count == 0)
            {
                locations.Add(new CompositionIssueLocation(isSummary ? slot.AddressSpaceId : finding.Identity.AddressSpaceId,
                    slot.SlotId, operationId: operationId));
            }
            CompositionIssueLocation? identityLocation = isSummary || finding.Identity.SourceRange is not null || operationId is not null
                ? locations[0] : null;
            string variant = !isSummary && finding.Issue is null && finding.Identity.SubjectId != slot.SlotId
                ? finding.Identity.SubjectId ?? string.Empty : string.Empty;
            findings.Add(new SlotFinding(new CompositionIssueCauseRef(CompositionIssueSource.Input,
                finding.Identity.IssueCode, slot.SlotId, variant, identityLocation), finding.Severity,
                new CompositionIssueInputDetail(isSummary ? retained : null, finding.NextAction), [.. locations.Distinct()]));
        }
        return [.. findings];
    }

    private sealed record SlotFinding(
        CompositionIssueCauseRef Cause,
        string Severity,
        CompositionIssueDetail Detail,
        CompositionIssueLocation[] Locations);
}
