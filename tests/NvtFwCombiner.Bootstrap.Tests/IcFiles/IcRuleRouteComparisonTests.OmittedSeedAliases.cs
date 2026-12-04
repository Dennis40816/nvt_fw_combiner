// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the two existing whole-region alias paths with and without DP.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>NT51929 retains the product contract when its aliased DP seed is absent or present.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Nt51929AliasedSeedMatchesProduct(bool includeDp)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) =
                InventorySelection("NT51929", "nt51929-ab-merge-512k-ab-merge-ic-count1");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            ImmutableDictionary<string, IcFactValue> facts = includeDp
                ? inventory.Facts.SetItem("dp-ab-input", IcFactValue.Boolean(true))
                : inventory.Facts.Remove("dp-ab-input");
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, facts)).Value;
            CompiledComposition product = Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), rule);
            IcRuleCompileRequest request = AliasSeedRequest(catalog, rule, includeDp);

            IcRuleRouteComparisonResult comparison = CompareCompiled(product, rule, IcRuleCompiler.Compile(catalog, rule, request), inputs: request.Inputs);

            Assert.True(comparison.Compared && comparison.Status == "PASS", comparison.Detail);
        }

        /// <summary>The Desay candidate keeps its complete product contract without promoting a shipped route.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Nt51951DesayAliasedSeedMatchesProduct(bool includeDp)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            ImmutableDictionary<string, IcFactValue> facts = ImmutableDictionary<string, IcFactValue>.Empty
                .Add("tp-a-input", IcFactValue.Boolean(true)).Add("tp-b-input", IcFactValue.Boolean(true));
            facts = includeDp ? facts.Add("dp-ab-input", IcFactValue.Boolean(true)) : facts;
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog,
                "NT51951", "nt51951-ab-merge-desay@nt51951-ab-desay-1024k", facts)).Value;
            string[] slots = [.. rule.Plan.UsesInputs.Where(slot => includeDp || slot != "dp-ab-input")];
            V2CompositionPlanCompileResult product = Comparison.Products.GetOrCompile("omitted-seed-desay", new { slots }, () =>
                BuiltInV2BundleRegistry.All["nt51950-ab-merge"].Compile(
                    "nt51951-ab-merge-desay", "0.2.1", "NT51951", ExperienceIds.AbMerge, 0x100000,
                    requestedTopology: null, resolutionArtifacts: [], selectedInputSlotIds: slots));
            Assert.True(product.IsCompiled, string.Join(" | ", product.Issues.Select(static issue => issue.Message)));
            IcRuleCompileRequest request = AliasSeedRequest(catalog, rule, includeDp);

            IcRuleRouteComparisonResult comparison = CompareCompiled(product.CompiledComposition!, rule,
                IcRuleCompiler.Compile(catalog, rule, request), inputs: request.Inputs);

            if (includeDp)
            {
                // The unregistered Desay candidate has no IC declaration for this warning yet. The comparer must keep the gap visible.
                Assert.Equal("addressSpaces[1].unexpectedInputLengthIssueCode: expected=DESAY_DP_SIZE_WARNING, actual=<null>", comparison.Detail);
                return;
            }
            Assert.True(comparison.Compared && comparison.Status == "PASS", comparison.Detail);
        }
    }

    private static IcRuleCompileRequest AliasSeedRequest(IcRuleCatalog catalog, IcRuleSelection rule, bool includeDp)
    {
        IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
        return request with { Inputs = [.. request.Inputs.Where(input => includeDp || input.SlotId != "dp-ab-input")] };
    }
}
