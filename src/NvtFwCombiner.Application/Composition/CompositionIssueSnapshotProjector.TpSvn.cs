// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public static partial class CompositionIssueSnapshotProjector
{
    /// <summary>
    /// Wraps the accepted session's original observations without reading files or decoding metadata.
    /// Requires the post-adoption authoring identity, including terminal Error batches; stale evidence throws.
    /// A session without an exact capability or an accepted inspection, such as an AB input blocked before compilation,
    /// also throws: call this only when <see cref="ActiveSessionSnapshot.ExactCapability"/> is present and the inspection is accepted.
    /// General has no declared TP SVN observations and returns an empty read-only collection.
    /// </summary>
    public static IReadOnlyList<CompositionIssueTpSvnInput> CreateTpSvnInputs(
        ActiveSessionSnapshot session, CompositionIssueSnapshotIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(identity);
        ValidateIdentity(identity);
        if (identity.Stage != CompositionIssueStage.Authoring ||
            identity.WorkflowId != session.WorkflowId || identity.RouteId != session.SelectedRouteId ||
            identity.Revision != session.AuthoringRevision || identity.Publication != session.ResolutionToken)
        {
            throw new ArgumentException("TP SVN inputs require the accepted session's complete authoring scope.", nameof(identity));
        }
        bool general = session.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace;
        ResolvedCapability? capability = session.ExactCapability;
        if (capability is null || capability.Identity.WorkflowId != session.WorkflowId ||
            capability.Identity.RouteId != session.SelectedRouteId || capability.ResolutionToken != session.ResolutionToken ||
            capability.CapabilityFingerprint != session.CapabilityFingerprint ||
            capability.CompiledComposition.CompilationFingerprint != session.CompilationFingerprint)
        {
            throw new ArgumentException("TP SVN inputs require the accepted session's exact capability.", nameof(session));
        }
        if (general && session.InputSlotStatuses.Count == 0)
        {
            // GeneralSelectedFileInspection owns General captures; there is no TP SVN producer or slot inspection publication.
            return Array.AsReadOnly<CompositionIssueTpSvnInput>([]);
        }
        if (session.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection) is null || session.InputSlotStatuses.Count == 0 ||
            session.InputSlotStatuses.Count != session.Slots.Count(static slot => slot.SelectedPath is not null))
        {
            throw new ArgumentException("TP SVN inputs require one exact accepted inspection publication.", nameof(session));
        }
        List<CompositionIssueTpSvnInput> inputs = [];
        foreach (AuthoringInputSlotStatus status in session.InputSlotStatuses)
        {
            AuthoringSlotState? slot = session.Slots.SingleOrDefault(candidate => candidate.DefinitionId == status.SlotId);
            if (status.WorkflowId != session.WorkflowId || status.RouteId != session.SelectedRouteId ||
                status.AuthoringRevision != session.AuthoringRevision || status.ResolutionToken != session.ResolutionToken ||
                status.CapabilityFingerprint != session.CapabilityFingerprint ||
                status.CompilationFingerprint != session.CompilationFingerprint || !status.IsTerminal ||
                slot is null || slot.SelectedPath is null || slot.SelectedPath != status.SelectedPathHint ||
                slot.FileStamp != status.FileStamp || slot.Lifecycle != status.InspectionLifecycle ||
                (status.Inspection is { } content && status.FileStamp != new FileStamp(content.ActualLength, content.ActualSha256)) ||
                (status.Inspection is null && status.FileStamp is not null) ||
                (general && status.TpSvnObservations.Count != 0))
            {
                throw new ArgumentException("TP SVN observations must retain their accepted slot, capture and publication.", nameof(session));
            }
            inputs.AddRange(status.TpSvnObservations.Select(observation => new CompositionIssueTpSvnInput(
                identity, status.SlotId, observation.Observation, observation.RegionId)));
        }
        return Array.AsReadOnly(inputs.ToArray());
    }
}
