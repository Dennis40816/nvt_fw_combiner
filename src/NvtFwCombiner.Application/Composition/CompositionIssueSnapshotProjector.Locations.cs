// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Application.Composition;

public static partial class CompositionIssueSnapshotProjector
{
    private static void ValidateLayoutIdentity(CompositionIssueSnapshotIdentity identity, MemoryLayoutSnapshot? layout)
    {
        if (layout is not null && (layout.WorkflowId != identity.WorkflowId || layout.RouteId != identity.RouteId ||
            layout.ResolutionToken != identity.Publication || layout.AuthoringRevision != identity.Revision))
        {
            throw new ArgumentException("Issue coordinates must match the exact layout publication and authoring revision.", nameof(layout));
        }
    }

    private static CompositionIssueOccurrence Locate(CompositionIssueOccurrence occurrence, MemoryLayoutSnapshot? layout)
    {
        if (layout is null || layout.OutputWrites.Status == MemoryLayoutFactStatus.Unavailable)
        {
            return occurrence;
        }
        CompiledInputArtifactInspectionResult? shortInput = occurrence.Details.OfType<CompositionIssueInputDetail>()
            .Select(static detail => detail.Inspection).FirstOrDefault(static inspection =>
                inspection is { NextAction: CompiledInputArtifactInspectionNextAction.SelectCompatibleInput } &&
                inspection.ActualLength < inspection.RequiredEndExclusive);
        long? missingStart = shortInput?.ActualLength;
        List<CompositionIssueReference> references = [];
        foreach (CompositionIssueReference reference in occurrence.References)
        {
            List<CompositionIssueLocation> locations = [.. reference.Locations];
            HashSet<CompositionIssueLocation> knownLocations = [.. reference.Locations];
            foreach (CompositionIssueLocation location in reference.Locations)
            {
                if (reference.Detail is CompositionIssueTpSvnDetail && location.RegionId is not null)
                {
                    // A bank-local observation is not an output-layout coordinate.
                    continue;
                }
                if (location.OutputWriteKey is { } key && !layout.OutputWrites.Values.Any(write => write.Key == key))
                {
                    throw new ArgumentException("An issue write key must reference a declared write of this layout.", nameof(layout));
                }
                foreach (MemoryLayoutOutputWrite write in layout.OutputWrites.Values.Where(write => Matches(location, write, missingStart)))
                {
                    // Reference the complete declared relation. Do not turn an issue intersection into a new write range.
                    CompositionIssueLocation projected = new(outputWriteKey: write.Key);
                    if (knownLocations.Add(projected))
                    {
                        locations.Add(projected);
                    }
                }
            }
            references.Add(new CompositionIssueReference(reference.Cause, reference.Severity, reference.Detail,
                locations));
        }
        return new CompositionIssueOccurrence(occurrence.OccurrenceId, occurrence.Severity,
            references, occurrence.NavigationTarget);
    }

    private static bool Matches(CompositionIssueLocation location, MemoryLayoutOutputWrite write, long? missingStart)
    {
        return location.OutputWriteKey is { } key
            ? key == write.Key
            : (location.OperationId is null || location.OperationId == write.OperationId) &&
                (location.SourceRange is { } source
                    ? location.AddressSpaceId == write.SourceSpaceId && location.SlotId == write.SourceSlotId &&
                        write.SourceRange is { } input && input.Overlaps(source) &&
                        (missingStart is null || input.EndExclusive > missingStart)
                    : location.OutputRange is { } output
                        ? location.AddressSpaceId == write.OutputRange.AddressSpaceId && write.OutputRange.Range.Contains(output)
                        : location.OperationId == write.OperationId &&
                            (location.SlotId is null || location.SlotId == write.SourceSlotId) &&
                            (location.AddressSpaceId is null || location.AddressSpaceId == write.SourceSpaceId));
    }
}
