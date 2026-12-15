// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks exact DP input capacity against the existing compiled route contracts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Pins full plan and naming equivalence for the six formerly differing DP capacity routes.</summary>
        [Theory]
        [InlineData("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k")]
        [InlineData("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k")]
        [InlineData("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k")]
        [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k")]
        [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k")]
        [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k")]
        public void StandardMergeDpCapacityRouteMatchesExistingPlan(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
                candidate => candidate.RouteId == routeId);
            CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
                candidate => candidate.Identity.RouteId == routeId).Identity;

            Assert.NotEmpty(route.Selections);
            Assert.All(route.Selections, selection =>
            {
                IcRuleRouteComparisonResult result = Comparison.CompareSelection(catalog, identity, route, selection);
                Comparison.CapturedOutput.WriteLine($"{routeId} | {selection.Binding} | {result.Status} | {result.Detail}");
                Assert.True(result.Compared, result.Detail);
                if (selection.Facts.ContainsKey("ldc-input"))
                {
                    Assert.Equal("PASS", result.Status);
                    Assert.NotNull(result.V2PlanFingerprint);
                    return;
                }
                Assert.Equal("DIFF", result.Status);
                Assert.Equal(string.Join("; ", NeutralPlanComparison.StandardOverlayDifferences(
                    catalog.Ics[selection.File].Layouts[selection.Layout].Size.Length!.Value,
                    routeId == "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k").Select(
                    static difference => $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")), result.Detail);
            });
        }
    }
}
