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
        return new CapabilityActionAvailability(blockers.Select(static (blocker, index) => new RankedBlocker((BlockerRank)index, blocker)));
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
            new ByteRange(4, 2));
        if (inspection is not null && severity != CompiledInputArtifactInspectionSeverity.Valid)
        {
            inspection = CompiledInputArtifactInspectionService.WithPrimaryFinding(inspection, code!,
                severity == CompiledInputArtifactInspectionSeverity.Blocking
                    ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning,
                CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes);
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

    private static ActiveSessionSnapshot TpSvnSession(
        AuthoringInputSlotStatus? status = null, bool publishInspection = true,
        AuthoringRevision? revision = null, string workflowId = ExperienceIds.StandardMerge,
        bool includeStatuses = true, ResolvedCapability? exactCapability = null, ResolutionToken? publication = null)
    {
        // General Merge has no physical map, so it cannot carry a declaration. Its owner never reads one.
        ResolvedCapability capability = exactCapability ?? CreateCapability(workflowId,
            metadataPlan: workflowId == ExperienceIds.GeneralMerge ? MetadataPlanDefinition.Empty
                : Metadata.TpSvnMetadataProjectorTests.CapabilityPlan(workflowId),
            sourceSpaceId: TpSpace);
        AuthoringRevision currentRevision = revision ?? Identity.Revision;
        CompiledInputSpaceBinding binding = Assert.Single(capability.CompiledComposition.V2Details.InputContract.SpaceBindings);
        status ??= InspectWithWorkflowOwner(capability, currentRevision,
            new InputSelectionMemberReadiness(binding.SlotId, true, ResolvedChildReadiness.Ready, true, null, null),
            binding.AddressSpaceId, new byte[4], "source.bin");
        CapabilityRouteIdentity route = capability.Identity;
        return new ActiveSessionSnapshot(workflowId,
            new(route.RouteId, capability.CapabilityFingerprint, capability.CompiledComposition.CompilationFingerprint,
                publication ?? capability.ResolutionToken, currentRevision),
            true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant],
            [new AuthoringSlotState(binding.SlotId, "source.bin",
                new FileStamp(4, "df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
                status.InspectionLifecycle!.Value,
                status.InspectionLifecycle == AuthoringSlotLifecycle.Error
                    ? new AuthoringSlotIssueReference(AuthoringDerivedResultKind.Inspection, "inspection", status.InspectionIssueCode!) : null,
                acceptedBytes: includeStatuses ? null : new byte[4])], null, null,
            publishInspection ? [new AuthoringDerivedPublication(AuthoringDerivedResultKind.Inspection,
                "inspection", capability.CompiledComposition.CompilationFingerprint)] : [],
            capability, includeStatuses ? [status] : []);
    }

    private static AuthoringInputSlotStatus ForeignTpSvnStatus(ActiveSessionSnapshot original, int field)
    {
        AuthoringInputSlotStatus status = Assert.Single(original.InputSlotStatuses);
        CapabilityRouteIdentity route = original.ExactCapability!.Identity;
        return new AuthoringInputSlotStatus(
            field == 0 ? new CapabilityRouteIdentity(route.IcId, route.WorkflowId, route.IcCountVariant, "other-map") : route,
            field == 1 ? new ResolutionToken("other-publication") : status.ResolutionToken,
            field == 2 ? status.AuthoringRevision.Next() : status.AuthoringRevision,
            field == 3 ? new string('b', 64) : status.CapabilityFingerprint,
            field == 4 ? new string('b', 64) : status.CompilationFingerprint,
            field == 8 ? status.SelectionReadiness with { SlotId = "other-slot" } : status.SelectionReadiness,
            status.AddressSpaceId, status.InspectionLifecycle,
            field == 5 ? new FileStamp(4, new string('b', 64)) : status.FileStamp,
            field == 7 ? status.Inspection! with { ActualSha256 = new string('b', 64) } : status.Inspection,
            field == 6 ? "other.bin" : status.SelectedPathHint, status.Observation,
            status.AcceptedBytes, tpSvnObservations: status.TpSvnObservations);
    }

    private static CompositionIssueSnapshotIdentity TpSvnIdentity(ActiveSessionSnapshot session)
    {
        return new CompositionIssueSnapshotIdentity(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring);
    }

    private static CompositionIssueOccurrence ExpectedTpSvn(
        CompositionIssueSnapshotIdentity identity, string slotId, TpSvnObservation observation, ByteRange sourceRange, string? regionId = null)
    {
        CompositionIssueLocation location = new("flash", slotId, sourceRange: sourceRange, regionId: regionId);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.TpSvn,
            "metadata.tp-svn.not-stamped", slotId, "NotStamped", location);
        return new CompositionIssueOccurrence(new CompositionIssueOccurrenceId(identity, cause), CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Warning,
                new CompositionIssueTpSvnDetail(observation), [location])], new CompositionIssueSlotTarget(slotId));
    }
}
