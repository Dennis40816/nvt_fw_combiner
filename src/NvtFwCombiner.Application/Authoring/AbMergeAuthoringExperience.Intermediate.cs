// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class AbMergeAuthoringExperience
{
    internal (string? FileName, CompositionRefusal? Refusal) ResolveTpFirmwareFileName(
        ActiveSessionSnapshot session, CompositionOutputPreparation preparation)
    {
        if (session.WorkflowId != ExperienceIds.AbMerge)
        {
            return (null, null);
        }

        (_, CompiledOutputNamingRequirement? naming, CompositionRefusal? refusal) = CompileIntermediateCapability(session);
        return (naming is null ? null : CompiledOutputNameResolver.ResolveAbTpFirmwareFileName(
            naming, preparation.OutputName.OutputNaming!), refusal);
    }

    /// <summary>Compiles the mandatory intermediate; explicit Dummy needs none and returns three nulls.</summary>
    internal (ResolvedCapability? Capability, CompiledOutputNamingRequirement? Naming, CompositionRefusal? Refusal)
        CompileIntermediateCapability(ActiveSessionSnapshot session)
    {
        ResolvedCapability accepted = AcceptedSessionExecutionInputs.RequireCapability(
            session, ExperienceIds.AbMerge, session.SelectedIc, AuthoringDerivedResultKind.Inspection);
        ResolvedCapabilityRoute? route = _catalog.ResolveDynamicRoute(accepted.Identity.RouteId).Route;
        if (route is null || !_compiler.TryGetAbAuthoringDefinition(route,
                out CanonicalAbAuthoringDefinition? definition, out _))
        {
            return (null, null, new CompositionRefusal([
                new CompositionIssue("ab-merge.intermediate.publication-stale",
                    "The current AB declaration is unavailable for intermediate compilation."),
            ]));
        }

        if (GetAcceptedAbDpMode(accepted, definition) == AbMergeDpMode.Dummy)
        {
            return (null, null, null);
        }

        if (accepted.CompiledComposition.V2Details.InputContract.SelectionGroups.Any(
                static group => group.MinimumSelected > 0))
        {
            return (null, null, new CompositionRefusal([
                new CompositionIssue("ab-merge.intermediate.dp-required",
                    "The accepted AB route requires DP selection and cannot compile a TP-only intermediate."),
            ]));
        }

        if (definition.TpFirmwareNaming is not { } naming)
        {
            return (null, null, new CompositionRefusal([
                new CompositionIssue("ab-merge.intermediate.naming-unavailable",
                    "The accepted AB declaration must name its mandatory TP-firmware artifact."),
            ]));
        }

        _ = _compiler.TryCompilePublishedDynamicCapability(route.Identity, null, [],
            out _, out ResolvedCapability? intermediate, out IReadOnlyList<CompositionIssue> issues,
            CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(accepted),
            accepted.CompiledComposition.Plan.OutputInitialization.FillByte);
        return intermediate is null || issues.Count != 0 ||
            GetAcceptedAbDpMode(intermediate, definition) != AbMergeDpMode.Dummy ||
            intermediate.ResolutionToken != accepted.ResolutionToken
            ? (null, null, new CompositionRefusal(issues.Count != 0 ? issues : [
                new CompositionIssue("ab-merge.intermediate.compilation-failed",
                    "The mandatory Dummy intermediate could not be compiled from the accepted publication."),
            ]))
            : (intermediate, naming, null);
    }
}
