// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards the declared region instances that own the AB relocation.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>A relocation that names the bank instead of its declared instance does not compile.</summary>
    [Theory]
    [MemberData(nameof(PartialAbMergeRows))]
    public void PartialAbMergeRejectsAnUndeclaredRegionInstance(string routeId, string binding)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = PartialAbMergeRule(catalog, routeId, binding);
        IcStep transform = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Transform);
        rule = rule with
        {
            Plan = rule.Plan with
            {
                Steps = rule.Plan.Steps.Replace(transform, transform with
                {
                    AddendSource = ScalarTransformAddendSource.RegionInstanceDelta("a-bank", "b-bank"),
                }),
            },
        };

        IcRuleRouteComparisonResult comparison = CompareAbMerge(catalog, RouteIdentity(routeId), rule);

        Assert.NotEqual("PASS", comparison.Status);
        Assert.Contains("a-bank", comparison.Detail, StringComparison.Ordinal);
    }

    /// <summary>A bank that loses its declared instance cannot satisfy the relocation.</summary>
    [Theory]
    [MemberData(nameof(PartialAbMergeRows))]
    public void PartialAbMergeRejectsAMissingRegionInstance(string routeId, string binding)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = PartialAbMergeRule(catalog, routeId, binding);
        rule = rule with { Layout = rule.Layout with { Banks = [.. rule.Layout.Banks.Select(static bank => bank with { RegionInstance = null })] } };

        IcRuleRouteComparisonResult comparison = CompareAbMerge(catalog, RouteIdentity(routeId), rule);

        Assert.NotEqual("PASS", comparison.Status);
        Assert.Contains("a-tp-placement", comparison.Detail, StringComparison.Ordinal);
    }

    private static IcRuleSelection PartialAbMergeRule(IcRuleCatalog catalog, string routeId, string binding)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding);
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, binding, inventory.Facts)).Value;
    }
}
