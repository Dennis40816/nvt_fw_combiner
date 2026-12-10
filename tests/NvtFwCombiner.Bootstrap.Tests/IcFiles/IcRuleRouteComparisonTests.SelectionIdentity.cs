// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects consumer keys and exact declaration selection across independent bank publications.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Every published row has a distinct key before any consumer fixture is constructed.</summary>
        [Fact]
        public void EveryPublishedSelectionHasDistinctConsumerKey()
        {
            string[] keys = [.. IcRuleRouteComparisonFixture.LoadRoutes().SelectMany(route => route.Selections.Select(selection =>
                IcRuleRouteComparisonFixture.SelectionKey(route, selection)))];

            Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
        }

        /// <summary>All original rows retain their complete identity with the declared LDC discriminator.</summary>
        [Fact]
        public void OriginalSelectionConsumerKeysRemainUnchanged()
        {
            (IcRuleInventoryRoute Route, IcRuleInventorySelection Selection)[] original =
                [.. IcRuleRouteComparisonFixture.LoadRoutes().SelectMany(route => route.Selections
                    .Where(static selection => !selection.Facts.TryGetValue("setting.banks", out IcFactValue? banks) || banks.Text == "both")
                    .Where(selection => !IcRuleRouteComparisonFixture.SelectionKey(route, selection).Contains("|without=", StringComparison.Ordinal))
                    .Where(selection => route.IcId != "NT51951" || !selection.Facts.ContainsKey("ldc-input"))
                    .Select(selection => (route, selection)))];

            Assert.Equal(96, original.Length);
            Assert.All(original, static item => Assert.Equal(
                $"{item.Route.RouteId}|{item.Selection.Binding}|{item.Selection.Layout}|{item.Selection.Plan}" +
                    (item.Selection.Facts.ContainsKey("ldc-input") ? "|with=ldc-input" : string.Empty),
                IcRuleRouteComparisonFixture.SelectionKey(item.Route, item.Selection)));
        }

        /// <summary>Only the new B-only row extends the original both-bank key.</summary>
        [Fact]
        public void BOnlySelectionExtendsTheOriginalBothBankKey()
        {
            IcRuleInventoryRoute[] routes = [.. IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
                route.Selections.Any(static selection => selection.Facts.TryGetValue("setting.banks", out IcFactValue? banks) && banks.Text == "b"))];

            Assert.Equal(4, routes.Length);
            Assert.All(routes, static route =>
            {
                IcRuleInventorySelection both = Assert.Single(route.Selections, static selection => selection.Facts["setting.banks"].Text == "both");
                IcRuleInventorySelection b = Assert.Single(route.Selections, static selection => selection.Facts["setting.banks"].Text == "b");
                Assert.Equal(IcRuleRouteComparisonFixture.SelectionKey(route, both) + "|setting.banks=b",
                    IcRuleRouteComparisonFixture.SelectionKey(route, b));
            });
        }

        /// <summary>A different identity or an absent/different bank fact cannot match the declared selection.</summary>
        [Theory]
        [InlineData("binding")]
        [InlineData("layout")]
        [InlineData("plan")]
        [InlineData("bank")]
        [InlineData("missing-bank")]
        public void DeclarationSelectionRejectsDifferentIdentityOrFacts(string changed)
        {
            ArgumentNullException.ThrowIfNull(changed);
            IcCatalogSelectionDeclaration declaration = Comparison.Products.Catalog.PublishedRoutes.SelectMany(static route => route.Publication.Selections)
                .First(static selection => selection.Facts.TryGetValue("setting.banks", out IcFactValue? banks) && banks.Text == "both");
            ImmutableDictionary<string, IcFactValue> facts = changed == "bank"
                ? declaration.Facts.SetItem("setting.banks", IcFactValue.String("b"))
                : changed == "missing-bank" ? declaration.Facts.Remove("setting.banks") : declaration.Facts;

            bool matches = IcRuleRouteComparisonFixture.MatchesSelection(declaration,
                changed == "binding" ? "different" : declaration.BindingId,
                changed == "layout" ? "different" : declaration.LayoutId,
                changed == "plan" ? "different" : declaration.PlanId, facts);

            Assert.True(IcRuleRouteComparisonFixture.MatchesSelection(declaration,
                declaration.BindingId, declaration.LayoutId, declaration.PlanId, declaration.Facts));
            Assert.False(matches);
        }

        /// <summary>A bank layout using map-origin regions still forwards the partition owner's complete rejection.</summary>
        [Fact]
        public void IncompleteBankPartitionRemainsAProjectionFailure()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection seed) = Comparison.BankProofSelection("NT51950", "1-ic");
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, seed.Binding.Id, seed.Facts.SetItem("setting.banks", IcFactValue.String("a")))).Value;
            IcRuleRouteComparisonResult baseline = Comparison.CompareBankReplace(Comparison.Products.Catalog, identity, selection);
            IcNamingConsumerCase consumer = Assert.IsType<IcNamingConsumerCase>(
                Assert.IsType<IcContractProjectionComparisonResult>(baseline.Projection).NamingConsumer);
            IcLayout layout = selection.Layout with { Regions = selection.Layout.Regions.Remove("a-dp-before-tp") };
            layout = layout with
            {
                RegionIssues = RegionChecks.Check(layout.Id, layout.Size.Length ?? throw new InvalidDataException("No layout capacity."),
                    [.. layout.Regions.Values.Where(static region => region.Origin == "map")
                        .Select(static region => new ResolvedRegion(region.Id, region.Range, region.Parent, region.Mark))]),
            };

            IcContractProjection projected = IcContractProjector.Project(selection with { Layout = layout }, consumer.Compiled);

            Assert.Empty(selection.Layout.PhysicalRegions);
            Assert.Empty(selection.Layout.RegionIssues);
            Assert.NotEmpty(layout.RegionIssues);
            Assert.Equal(layout.RegionIssues[0],
                Assert.IsType<IcFileResult<FirmwareMapGeometry?>.Failure>(projected.MemoryGeometry).Error);
        }
    }
}
