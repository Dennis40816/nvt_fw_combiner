// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class AbMergeAuthoringExperience
{
    internal string? ResolveTpFirmwareFileName(ActiveSessionSnapshot session, CompositionOutputPreparation preparation)
    {
        if (session.WorkflowId != ExperienceIds.AbMerge)
        {
            return null;
        }

        _ = CompileIntermediateCapability(session, out CompiledOutputNamingRequirement? naming);
        return naming is null ? null : CompiledOutputNameResolver.ResolveAbTpFirmwareFileName(
            naming, preparation.OutputName.OutputNaming!);
    }

    internal ResolvedCapability? CompileIntermediateCapability(ActiveSessionSnapshot session,
        out CompiledOutputNamingRequirement? naming)
    {
        naming = null;
        ResolvedCapability accepted = AcceptedSessionExecutionInputs.RequireCapability(
            session, ExperienceIds.AbMerge, session.SelectedIc, AuthoringDerivedResultKind.Inspection);
        ResolvedCapabilityRoute? route = _catalog.ResolveDynamicRoute(accepted.Identity.RouteId).Route;
        if (route is null || !_compiler.TryGetAbAuthoringDefinition(route,
                out CanonicalAbAuthoringDefinition? definition, out _))
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue("ab-merge.intermediate.publication-stale",
                    "The current AB declaration is unavailable for intermediate compilation."),
            ]);
        }

        if (GetAcceptedAbDpMode(accepted, definition) == AbMergeDpMode.Dummy)
        {
            return null;
        }

        if (accepted.CompiledComposition.V2Details.InputContract.SelectionGroups.Any(
                static group => group.MinimumSelected > 0))
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue("ab-merge.intermediate.dp-required",
                    "The accepted AB route requires DP selection and cannot compile a TP-only intermediate."),
            ]);
        }

        naming = definition.TpFirmwareNaming ?? throw new CompositionPreRunRefusalException([
            new CompositionIssue("ab-merge.intermediate.naming-unavailable",
                "The accepted AB declaration must name its mandatory TP-firmware artifact."),
        ]);
        _ = _compiler.TryCompilePublishedDynamicCapability(route.Identity, null, [],
            out _, out ResolvedCapability? intermediate, out IReadOnlyList<CompositionIssue> issues,
            CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(accepted),
            accepted.CompiledComposition.Plan.OutputInitialization.FillByte);
        return intermediate is null || issues.Count != 0 ||
            GetAcceptedAbDpMode(intermediate, definition) != AbMergeDpMode.Dummy ||
            intermediate.ResolutionToken != accepted.ResolutionToken
            ? throw new CompositionPreRunRefusalException(issues.Count != 0 ? issues : [
                new CompositionIssue("ab-merge.intermediate.compilation-failed",
                    "The mandatory Dummy intermediate could not be compiled from the accepted publication."),
            ])
            : intermediate;
    }
}
