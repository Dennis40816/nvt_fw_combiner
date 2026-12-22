// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards the declared region instances that own the AB relocation.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {

    }

    /// <summary>Retains declared region-instance custody at the IC compiler boundary.</summary>
    public sealed partial class Group06
    {
        /// <summary>A relocation that names the bank instead of its declared instance does not compile.</summary>
        [Theory]
        [MemberData(nameof(PartialAbMergeRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PartialAbMergeRejectsAnUndeclaredRegionInstance(string routeId, string binding, bool includeLdc)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = PartialAbMergeRule(catalog, routeId, binding, includeLdc);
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

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value)))).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Contains("a-bank", error.Subject, StringComparison.Ordinal);
        }

        /// <summary>A bank that loses its declared instance cannot satisfy the relocation.</summary>
        [Theory]
        [MemberData(nameof(PartialAbMergeRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PartialAbMergeRejectsAMissingRegionInstance(string routeId, string binding, bool includeLdc)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = PartialAbMergeRule(catalog, routeId, binding, includeLdc);
            rule = rule with { Layout = rule.Layout with { Banks = [.. rule.Layout.Banks.Select(static bank => bank with { RegionInstance = null })] } };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value)))).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Contains("a-tp-placement", error.Subject, StringComparison.Ordinal);
        }
    }

    private static IcRuleSelection PartialAbMergeRule(IcRuleCatalog catalog, string routeId, string binding, bool includeLdc)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding, includeLdc);
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, binding, inventory.Facts)).Value;
    }
}
