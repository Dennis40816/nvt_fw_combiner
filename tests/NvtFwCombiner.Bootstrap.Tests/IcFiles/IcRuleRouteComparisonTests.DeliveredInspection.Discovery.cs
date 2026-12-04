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
        Assert.Equal(expected.ResolutionToken, right.ResolutionToken);
        Assert.Equal(expected.WorkflowId, right.WorkflowId);
        Assert.Equal(expected.IcId, right.IcId);
        Assert.Equal(expected.IcCountVariant, right.IcCountVariant);
        Assert.Equal(expected.PrerequisiteSlotId, right.PrerequisiteSlotId);
        Assert.Equal(expected.DiscoveryMember.RouteId, right.DiscoveryMember.RouteId);
        Assert.Equal(expected.AllowedExactMembers.Select(static member => member.RouteId),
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
