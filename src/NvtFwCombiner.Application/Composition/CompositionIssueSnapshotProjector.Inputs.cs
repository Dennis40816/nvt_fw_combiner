// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Application.Composition;

public static partial class CompositionIssueSnapshotProjector
{
    private static void AddInputs(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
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
            CompiledInputArtifactInspectionResult? inspection = slot.Inspection;
            // The slot's findings start with the inspection's, in order. A vendor-footer refusal publishes no inspection
            // detail: its finding does not have the operation that the inspection names.
            CompiledInputArtifactInspectionFinding? summary =
                inspection?.PrimaryFinding is { } primary && primary.CarriesDetailOf(inspection)
                    ? slot.InspectionFindings[inspection.Findings.TakeWhile(finding => !ReferenceEquals(finding, primary)).Count()]
                    : null;
            CompiledInputArtifactInspectionResult? retained = inspection is null || summary is null ? null : inspection with
            {
                ExpectedOuterLengths = Array.AsReadOnly([.. inspection.ExpectedOuterLengths]),
            };
            foreach (CompiledInputArtifactInspectionFinding finding in slot.InspectionFindings)
            {
                bool isSummary = ReferenceEquals(finding, summary);
                string? operationId = finding.Issue?.OperationId ?? (isSummary ? inspection!.IssueOperationId : null);
                List<CompositionIssueLocation> locations = [];
                if (finding.Identity.SourceRange is not null)
                {
                    locations.Add(finding.ToLocation(operationId));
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
                CompositionIssueCauseRef cause = new(CompositionIssueSource.Input,
                    finding.Identity.IssueCode, slot.SlotId, variant, identityLocation);
                CompositionIssueCauseRef reference = new(CompositionIssueSource.Input, cause.Code, slot.SlotId);
                Add(occurrences, identity, cause, reference, finding.Severity,
                    new CompositionIssueInputDetail(isSummary ? retained : null, finding.NextAction),
                    [.. locations.Distinct()], new CompositionIssueSlotTarget(slot.SlotId));
            }
        }
    }
}
