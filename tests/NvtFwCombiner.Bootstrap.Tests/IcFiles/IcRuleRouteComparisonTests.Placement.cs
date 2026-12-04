// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards product placement policy against missing IC declarations.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Removing placed-write cannot remove the product-owned placement policy.</summary>
        [Fact]
        public void MissingPlacedWriteIsRefusedWithProductPolicyStillPresent()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51929", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleRouteComparisonResult baseline = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            Assert.True(baseline.Compared && baseline.Status == "PASS", baseline.Detail);
            IcStep integrity = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[integrity.Run!]);
            Assert.NotNull(declaration.Placement);
            catalog = catalog with { Invocations = catalog.Invocations.SetItem(declaration.Id, declaration with { Placement = null }) };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);

            Comparison.CapturedOutput.WriteLine(comparison.Detail);
            Assert.Equal("DIFF", comparison.Status);
            Assert.True(comparison.Compared);
            Assert.Equal(baseline.V2PlanFingerprint, comparison.V2PlanFingerprint);
            Assert.Equal("IC-rule compile rejected: InvalidCompilation; hostAuthority.operations[0].writeRanges[8]: " +
                "expected=[192512, 225280)/32768, actual=<null>", comparison.Detail);
        }
    }
}
