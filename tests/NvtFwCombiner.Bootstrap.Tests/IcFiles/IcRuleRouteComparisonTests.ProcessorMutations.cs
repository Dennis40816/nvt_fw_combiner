// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Proves processor declaration mutations remain independent of the compiled product.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Identity, tool binding and unused write authority cannot be copied back from the product.</summary>
        [Theory]
        [InlineData("processorId")]
        [InlineData("toolBindingId")]
        [InlineData("declaredWrites")]
        public void ChangedIcProcessorFactIsDetectedAgainstHostAuthority(string field)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51929",
                "nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleRouteComparisonResult baseline = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            Assert.True(baseline.Compared && baseline.Status == "PASS", baseline.Detail);
            IcStep integrity = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[integrity.Run!]);
            IcExternalInvocation changed = field switch
            {
                "processorId" => declaration with { InvocationId = declaration.InvocationId + ".changed" },
                "toolBindingId" => declaration with { ToolId = declaration.ToolId + "-changed" },
                "declaredWrites" => declaration with
                {
                    MayWrite = [.. declaration.MayWrite.Where(endpoint =>
                        IcRuleRanges.Resolve(rule.Layout, endpoint).Range != rule.Layout.Regions["normal-ctrlram"].Range)],
                },
                _ => throw new ArgumentException("Unknown mutation.", nameof(field)),
            };
            catalog = catalog with { Invocations = catalog.Invocations.SetItem(declaration.Id, changed) };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);

            Assert.True(comparison.Compared, comparison.Detail);
            Assert.Equal("DIFF", comparison.Status);
            Assert.Contains("hostAuthority.", comparison.Detail, StringComparison.Ordinal);
        }

        /// <summary>Both narrower and wider header or CtrlRAM declarations differ from host-resolved authority.</summary>
        [Theory]
        [InlineData(false, -1, "hostAuthority.operations[0].writeRanges")]
        [InlineData(false, 1, "staticDeclaration.writeContainment")]
        [InlineData(true, -1, "hostAuthority.operations[0].writeRanges")]
        [InlineData(true, 1, "hostAuthority.operations[0].writeRanges")]
        public void ChangedIcWriteRangeIsDetectedAfterHostNarrowing(bool ctrlRam, int delta, string expectedPath)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51929",
                "nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleRouteComparisonResult baseline = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            Assert.True(baseline.Compared && baseline.Status == "PASS", baseline.Detail);
            IcStep integrity = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[integrity.Run!]);
            IcEndpoint endpoint = ctrlRam
                ? declaration.MayWrite.First(endpoint => IcRuleRanges.Resolve(rule.Layout, endpoint).Range == rule.Layout.Regions["normal-ctrlram"].Range)
                : declaration.MayWrite[0];
            IcAddressedRange original = IcRuleRanges.Resolve(rule.Layout, endpoint);
            IcEndpoint changed = new IcEndpoint.Absolute(original.Space,
                new ByteRange(original.Range.Start, checked(original.Range.Length + delta)), endpoint.Mark);
            catalog = catalog with
            {
                Invocations = catalog.Invocations.SetItem(declaration.Id,
                    declaration with { MayWrite = declaration.MayWrite.Replace(endpoint, changed) }),
            };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);

            Assert.True(comparison.Compared, comparison.Detail);
            Assert.Equal("DIFF", comparison.Status);
            Assert.Contains(expectedPath, comparison.Detail, StringComparison.Ordinal);
        }
    }
}
