// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Ensures source-bound transition checks reject both kinds of foreign fingerprint.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>A V2 fingerprint cannot stand in for an IC discovery or allowed exact member.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task DeliveredDiscoveryRejectsForeignSourceFingerprintsAsync(bool changeDiscovery)
        {
            (CompositionHostServices v2, CompositionHostServices current) = await Comparison.MetadataBatchHostsAsync();
            CanonicalCapabilityCatalogSnapshot catalog = current.Catalog.GetCurrentSnapshot();
            ResolvedCapabilityRoute route = catalog.DynamicRoutes.First(static item =>
                item.Identity.IcId == "NT51950" && item.Identity.WorkflowId == ExperienceIds.StandardMerge);
            ReviewedDiscoveryTransition transition = catalog.ResolveReviewedDiscoveryTransition(route, CompositionAddressSpaceIds.TpInput);
            AssertInspectionDiscoverySource(transition, current);
            string foreign = Assert.Single(v2.Catalog.GetCurrentSnapshot().DynamicRoutes,
                item => item.Identity == route.Identity).CapabilityFingerprint;
            Assert.NotEqual(route.CapabilityFingerprint, foreign);
            ReviewedDiscoveryTransition changed = new(transition.ResolutionToken, transition.WorkflowId,
                transition.IcId, transition.IcCountVariant,
                changeDiscovery ? transition.DiscoveryMember with { CapabilityFingerprint = foreign } : transition.DiscoveryMember,
                transition.PrerequisiteSlotId,
                changeDiscovery ? transition.AllowedExactMembers : transition.AllowedExactMembers.Select(member =>
                    member.RouteId == route.Identity.RouteId ? member with { CapabilityFingerprint = foreign } : member));

            _ = Assert.ThrowsAny<XunitException>(() => AssertInspectionDiscoverySource(changed, current));
        }
    }
}
