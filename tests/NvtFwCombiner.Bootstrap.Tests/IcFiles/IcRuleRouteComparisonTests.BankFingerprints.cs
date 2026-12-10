// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Recomputes published bank pins from the canonical V2 bank request.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Every published banks selection pins the fingerprint of its canonical V2 plan.</summary>
        [Fact]
        public void EveryPublishedBankFingerprintMatchesItsCanonicalV2Plan()
        {
            (IcPublishedRoute Route, IcCatalogSelectionDeclaration Selection)[] rows = [.. Comparison.Products.Catalog.PublishedRoutes
                .SelectMany(static route => route.Publication.Selections.Where(static selection => selection.Facts.ContainsKey("setting.banks"))
                    .Select(selection => (route, selection)))];
            Assert.NotEmpty(rows);

            Assert.All(rows, row =>
            {
                IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(Comparison.Products.Catalog,
                    row.Route.Publication.Axes.IcId, row.Selection.BindingId, row.Selection.Facts)).Value;
                string fingerprint = Comparison.WriteCanonicalBankFingerprint(row.Route.RouteId, rule);

                Assert.Equal(row.Selection.V2PlanFingerprint, fingerprint);
            });
        }
    }

    private string WriteCanonicalBankFingerprint(string routeId, IcRuleSelection rule)
    {
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest _,
            ImmutableArray<PlanDifference> _) = PrepareCanonicalBankComparison(products.Catalog, RouteIdentity(routeId), rule,
            0, false, out string blocker) ?? throw new InvalidDataException(blocker);
        string fingerprint = CompiledComposition.FingerprintRulePlan(prepared.Plan);
        output.WriteLine(routeId + " | banks=" + rule.Facts["setting.banks"].Text + " | v2-plan-fingerprint=" + fingerprint);
        return fingerprint;
    }

}
