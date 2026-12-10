// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks discovery fingerprints against each publication before comparing transition values.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static void AssertInspectionDiscoveryEqual(ReviewedDiscoveryTransition? expected,
        ReviewedDiscoveryTransition? actual, CompositionHostServices v2, CompositionHostServices current)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }
        ReviewedDiscoveryTransition right = Assert.IsType<ReviewedDiscoveryTransition>(actual);
        AssertInspectionDiscoverySource(expected, v2);
        AssertInspectionDiscoverySource(right, current);
        // The V2 host publishes the frozen V2 policy, so each token is checked against its own host,
        // like the catalog tokens of the delivered inspection.
        Assert.Equal(v2.Catalog.GetCurrentSnapshot().ResolutionToken, expected.ResolutionToken);
        Assert.Equal(current.Catalog.GetCurrentSnapshot().ResolutionToken, right.ResolutionToken);
        Assert.Equal(expected.WorkflowId, right.WorkflowId);
        Assert.Equal(expected.IcId, right.IcId);
        Assert.Equal(expected.IcCountVariant, right.IcCountVariant);
        Assert.Equal(expected.PrerequisiteSlotId, right.PrerequisiteSlotId);
        Assert.Equal(expected.DiscoveryMember.RouteId, right.DiscoveryMember.RouteId);
        // Owner decision 2026-12-09: only the exactly pinned retired Standard capacity routes leave the member set.
        Assert.Equal(expected.AllowedExactMembers.Select(static member => member.RouteId)
                .Where(static routeId => !RetiredStandardRouteIds.Contains(routeId, StringComparer.Ordinal)),
            right.AllowedExactMembers.Select(static member => member.RouteId));
    }

    private static void AssertInspectionDiscoverySource(ReviewedDiscoveryTransition transition, CompositionHostServices host)
    {
        CanonicalCapabilityCatalogSnapshot catalog = host.Catalog.GetCurrentSnapshot();
        ResolvedCapability? capability = catalog.Capabilities.SingleOrDefault(item =>
            item.Identity.RouteId == transition.DiscoveryMember.RouteId);
        ReviewedDiscoveryTransition published = capability is not null
            ? catalog.ResolveReviewedDiscoveryTransition(capability, transition.PrerequisiteSlotId)
            : catalog.ResolveReviewedDiscoveryTransition(Assert.Single(catalog.DynamicRoutes, route =>
                route.Identity.RouteId == transition.DiscoveryMember.RouteId), transition.PrerequisiteSlotId);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(published, transition,
            "Inspection.Catalog.DiscoveryTransition.Source"));
    }
}
