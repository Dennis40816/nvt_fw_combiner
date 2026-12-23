// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Capabilities;

internal sealed partial class CanonicalCapabilityCompilerAdapter
{
    internal CanonicalMapSelectionPrerequisite? GetStandardMapSelectionPrerequisite(string icId)
    {
        return DynamicCompiler.Value.GetMapSelectionPrerequisite(IcIdentifier.Normalize(icId), ExperienceIds.StandardMerge);
    }

    internal bool TryGetPublishedStandardVersionRoute(string icId, out ResolvedCapabilityRoute? route,
        out CanonicalMapSelectionPrerequisite? prerequisite, out IReadOnlyList<CompositionIssue> issues)
    {
        prerequisite = GetStandardMapSelectionPrerequisite(icId);
        route = null;
        issues = [];
        if (prerequisite is null) { return false; }
        ResolvedCapabilityRoute[] routes = [.. (_catalog.TryGetCurrentSnapshot()?.DynamicRoutes ?? [])
            .Where(candidate => candidate.Identity.IcId == IcIdentifier.Normalize(icId) &&
                candidate.Identity.WorkflowId == ExperienceIds.StandardMerge &&
                candidate.Identity.IcCountVariant == SelectorFreeIcCountVariant)];
        if (routes.Length == 1) { route = routes[0]; }
        else
        {
            issues = [new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable,
            "Version selection requires one published Standard map-set route.")];
        }
        return true;
    }

    private bool TryCompileStandardVersionSelection(ResolvedCapabilityRoute route, ReadOnlyMemory<byte> captured,
        CanonicalMapSelectionPrerequisite prerequisite, IReadOnlyCollection<string> slots,
        out CompiledComposition? composition, out ResolvedCapability? capability,
        out IReadOnlyList<CompositionIssue> issues, byte? outputFillByte = null)
    {
        composition = null;
        capability = null;
        if (route.Authoring.Value != CapabilityAuthoringAvailability.Available)
        {
            issues = [new CompositionIssue(CapabilityCatalogIssueCodes.AuthoringUnavailable,
                "The selected Standard route is unavailable for authoring.")];
            return false;
        }
        CanonicalCapabilityCatalogSnapshot? snapshot = _catalog.TryGetCurrentSnapshot();
        if (snapshot is null || !snapshot.TryGetDynamic(route.Identity.RouteId, out ResolvedCapabilityRoute? current) ||
            !ReferenceEquals(current, route))
        {
            issues = [new CompositionIssue(AuthoringSessionIssueCodes.StalePublication,
                "The canonical Standard publication changed during version selection.")];
            return false;
        }
        CompileAndBindDynamicRoute(route, new(route.Identity, slots,
                OutputFillByte: outputFillByte, MapCapacity: prerequisite.MapCapacity),
            captured: (snapshot, [new FirmwareArtifactPayload(prerequisite.SlotId, captured.Span)]))
            .CopyTo(out composition, out capability, out issues);
        return true;
    }
}
