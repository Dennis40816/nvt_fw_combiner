// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static readonly CapabilityRouteIdentity Route = new("SYNTHETIC", ExperienceIds.StandardMerge, "single", "map");
    private static readonly ResolutionToken Token = new("synthetic-publication");
    private static readonly CompositionIssueSnapshotIdentity Identity = new(
        ExperienceIds.StandardMerge, Route.RouteId, new AuthoringRevision(7), Token, CompositionIssueStage.Authoring);

    private static CapabilityActionAvailability Availability(params CapabilityActionBlocker[] blockers)
    {
        return new CapabilityActionAvailability(blockers.Select(static (blocker, index) => new RankedBlocker(index, blocker)));
    }

    private static AuthoringInputSlotStatus Slot(
        string slotId,
        string? code,
        CompiledInputArtifactInspectionSeverity severity,
        AuthoringSlotLifecycle? lifecycle = null,
        long[]? expectedLengths = null,
        CompiledInputArtifactObservationResult? observation = null)
    {
        CompiledInputArtifactInspectionResult? inspection = code is null ? null : new(
            "source-" + slotId, slotId, 6, Hash, 4, expectedLengths ?? [4], new ByteRange(0, 4), Hash,
            new ByteRange(4, 2), severity, code, severity == CompiledInputArtifactInspectionSeverity.Blocking,
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes);
        if (inspection is { Severity: not CompiledInputArtifactInspectionSeverity.Valid })
        {
            inspection = inspection with { Findings = [CompiledInputArtifactInspectionFinding.FromSummary(inspection)] };
        }
        AuthoringSlotLifecycle health = lifecycle ?? (severity switch
        {
            CompiledInputArtifactInspectionSeverity.Valid => observation is null
                ? AuthoringSlotLifecycle.Verified : AuthoringSlotLifecycle.Warning,
            CompiledInputArtifactInspectionSeverity.Warning => AuthoringSlotLifecycle.Warning,
            CompiledInputArtifactInspectionSeverity.Blocking => AuthoringSlotLifecycle.Error,
            _ => throw new ArgumentOutOfRangeException(nameof(severity)),
        });
        return new AuthoringInputSlotStatus(Route, Token, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness(slotId, true, ResolvedChildReadiness.Ready, true, null, null),
            "source-" + slotId, health, null, inspection, observation: observation);
    }

    private static CompositionIssueOccurrence ExpectedInput(
        AuthoringInputSlotStatus slot,
        string severity = CompositionIssueSeverity.Warning,
        CapabilityActionBlocker? blocker = null)
    {
        CompositionIssueLocation location = new(slot.AddressSpaceId, slot.SlotId,
            operationId: slot.Inspection!.IssueOperationId, sourceRange: new ByteRange(4, 2));
        CompositionIssueCauseRef reference = new(CompositionIssueSource.Input, slot.Inspection.IssueCode, slot.SlotId);
        CompositionIssueCauseRef cause = reference with { Location = location };
        List<CompositionIssueReference> references = [new(reference, severity,
            new CompositionIssueInputDetail(slot.Inspection, slot.InspectionNextAction), [location])];
        if (blocker is not null)
        {
            references.Add(new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.Capability,
                blocker.Code, blocker.SubjectId, blocker.Dimension.ToString()), blocker.Severity!,
                new CompositionIssueBlockerDetail(blocker), []));
        }
        return new CompositionIssueOccurrence(new CompositionIssueOccurrenceId(Identity, cause), severity,
            references,
            new CompositionIssueSlotTarget(slot.SlotId));
    }
}
