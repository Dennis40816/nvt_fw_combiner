// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class AbMergeAuthoringExperience
{
    internal ResolvedCapability? CompileIntermediateCapability(ActiveSessionSnapshot session)
    {
        ResolvedCapability accepted = AcceptedSessionExecutionInputs.RequireCapability(
            session, ExperienceIds.AbMerge, session.SelectedIc, AuthoringDerivedResultKind.Inspection);
        ResolvedCapabilityRoute? route = _catalog.ResolveDynamicRoute(accepted.Identity.RouteId).Route;
        if (route is null || !_compiler.TryGetAbAuthoringDefinition(route,
                out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues))
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue("ab-merge.intermediate.publication-stale",
                    "The current AB declaration is unavailable for intermediate compilation."),
            ]);
        }

        if (GetAcceptedAbDpMode(accepted, definition) == AbMergeDpMode.Dummy ||
            definition.SelectionGroupMemberSlotIds.Count == 0 ||
            accepted.CompiledComposition.V2Details.InputContract.SelectionGroups.Any(
                static group => group.MinimumSelected > 0))
        {
            return null;
        }

        string[] selectedSlots = [.. accepted.CompiledComposition.V2Details.InputContract.Slots
            .Where(slot => definition.OptionalSelectionGroupMemberSlotIds.Contains(slot.SlotId, StringComparer.Ordinal))
            .Select(static slot => slot.SlotId)];
        _ = _compiler.TryCompilePublishedDynamicCapability(route.Identity, null, selectedSlots,
            out _, out ResolvedCapability? intermediate, out issues,
            CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(accepted));
        return intermediate is null || issues.Count != 0 ||
            intermediate.ResolutionToken != accepted.ResolutionToken
            ? throw new CompositionPreRunRefusalException(issues.Count != 0 ? issues : [
                new CompositionIssue("ab-merge.intermediate.compilation-failed",
                    "The mandatory Dummy intermediate could not be compiled from the accepted publication."),
            ])
            : intermediate;
    }
}
