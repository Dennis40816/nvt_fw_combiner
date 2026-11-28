// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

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

    // A1 integration seam: replace only this method with the owner's complete finding list.
    // Delete the primary-result adaptation when that list is available; never run an evaluator here.
    private static SlotFinding[] ReadCurrentSlotFindings(AuthoringInputSlotStatus slot)
    {
        List<SlotFinding> findings = [];
        if (slot.Inspection is { Severity: not CompiledInputArtifactInspectionSeverity.Valid } inspection)
        {
            string severity = inspection.Severity switch
            {
                CompiledInputArtifactInspectionSeverity.Blocking => CompositionIssueSeverity.Error,
                CompiledInputArtifactInspectionSeverity.Warning => CompositionIssueSeverity.Warning,
                CompiledInputArtifactInspectionSeverity.Valid => CompositionIssueSeverity.Info,
                _ => throw new ArgumentOutOfRangeException(nameof(slot)),
            };
            List<CompositionIssueLocation> locations = [];
            if (inspection.DiagnosticEvidence is { SourceRange: { } source } evidence)
            {
                locations.Add(new CompositionIssueLocation(evidence.AddressSpaceId, slot.SlotId,
                    operationId: inspection.IssueOperationId, sourceRange: source));
            }
            if (inspection.IgnoredTrailingRange is { } trailing)
            {
                locations.Add(new CompositionIssueLocation(slot.AddressSpaceId, slot.SlotId,
                    operationId: inspection.IssueOperationId, sourceRange: trailing));
            }
            if (locations.Count == 0)
            {
                locations.Add(new CompositionIssueLocation(slot.AddressSpaceId, slot.SlotId, operationId: inspection.IssueOperationId));
            }
            CompiledInputArtifactInspectionResult retained = inspection with
            {
                ExpectedOuterLengths = Array.AsReadOnly([.. inspection.ExpectedOuterLengths]),
            };
            findings.Add(new SlotFinding(new CompositionIssueCauseRef(CompositionIssueSource.Input, inspection.IssueCode, slot.SlotId,
                Location: locations[0]), severity,
                new CompositionIssueInputDetail(retained, inspection.NextAction), [.. locations.Distinct()]));
        }
        else if (slot.IsTerminal && slot.BlocksBuild && slot.InspectionIssueCode is { } code)
        {
            findings.Add(new SlotFinding(new CompositionIssueCauseRef(CompositionIssueSource.Input, code, slot.SlotId), CompositionIssueSeverity.Error,
                new CompositionIssueInputDetail(null, slot.InspectionNextAction),
                [new CompositionIssueLocation(slot.AddressSpaceId, slot.SlotId)]));
        }
        findings.AddRange(slot.InspectionAdvisories.Select(advisory => new SlotFinding(
            new CompositionIssueCauseRef(CompositionIssueSource.Input, advisory.IssueCode, slot.SlotId), CompositionIssueSeverity.Warning,
            new CompositionIssueInputDetail(null, advisory.NextAction),
            [new CompositionIssueLocation(slot.AddressSpaceId, slot.SlotId)])));
        return [.. findings];
    }

    private sealed record SlotFinding(
        CompositionIssueCauseRef Cause,
        string Severity,
        CompositionIssueDetail Detail,
        CompositionIssueLocation[] Locations);
}
