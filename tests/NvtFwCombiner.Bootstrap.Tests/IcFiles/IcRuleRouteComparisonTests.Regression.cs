// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins route dispositions and guards the repaired comparison-fixture selections.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Requires the complete non-PASS route set and the declared reason for each failure.</summary>
        [Fact]
        public void NonPassRoutesAndReasonsRemainExplicitlyPinned()
        {
            Dictionary<string, (string Status, string Reason)> expected = ExpectedNonPassRows();
            Dictionary<string, IcRuleRouteComparisonResult[]> actual = Comparison.NonPassSnapshot();

            AssertNonPassSnapshot(expected, actual);
        }

        /// <summary>Proves the snapshot assertion rejects a new fallback and a changed known reason.</summary>
        [Theory]
        [InlineData("unexpected-route", "known reason")]
        [InlineData("known-route", "different reason")]
        public void NonPassSnapshotRejectsUnlistedFallbackOrChangedReason(string routeId, string reason)
        {
            Dictionary<string, (string Status, string Reason)> expected = new(StringComparer.Ordinal)
            {
                ["known-route"] = ("BLOCKED", "known reason"),
            };
            Dictionary<string, IcRuleRouteComparisonResult[]> actual = new(StringComparer.Ordinal)
            {
                [routeId] = [new IcRuleRouteComparisonResult("BLOCKED", false, reason)],
            };

            _ = Assert.ThrowsAny<XunitException>(() => AssertNonPassSnapshot(expected, actual));
        }

        /// <summary>Uses the same Common FW version or LDC selection for both actual compiler paths.</summary>
        [Theory]
        [InlineData("NT51925", "nt51925-standard-merge-256k", false)]
        [InlineData("NT51925", "nt51925-standard-merge-fw2-256k", false)]
        [InlineData("NT51928", "nt51928-standard-merge-256k", false)]
        [InlineData("NT51928", "nt51928-standard-merge-512k", true)]
        public void GroupedStandardRouteUsesItsExactTypedSelection(string icId, string layoutId, bool ldc)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection(icId, layoutId);
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, selection.Binding, selection.Facts)).Value;
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(route.RouteId);

            CompiledComposition existing = Comparison.CompileSelectedStandard(identity, rule);
            IcRuleRouteComparisonResult comparison = Comparison.CompareSelection(catalog, identity, route, selection);

            Assert.Equal(layoutId, existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Equal(ldc, existing.Plan.AddressSpaces.Any(static space => space.AddressSpaceId == "ldc-input"));
            Assert.True(comparison.Compared, comparison.Detail);
        }

        /// <summary>Runs a concrete mapping through every canonical logical-output General Merge route.</summary>
        [Theory]
        [InlineData("NT51917")]
        [InlineData("NT51919")]
        [InlineData("NT51923")]
        [InlineData("NT51926")]
        [InlineData("NT51927")]
        [InlineData("NT51928")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        [InlineData("NT51950")]
        [InlineData("NT51951")]
        public void GeneralMergeRouteComparesConcreteMapping(string icId)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection(icId, "logical-output");
            IcRuleCatalog catalog = Comparison.Products.Catalog;

            IcRuleRouteComparisonResult comparison = Comparison.CompareSelection(catalog, Comparison.RouteIdentity(route.RouteId), route, selection);

            Assert.True(comparison.Status == "PASS", comparison.Detail);
            Assert.True(comparison.Compared, comparison.Detail);
        }

        /// <summary>Compares the DP mapping authorized by the exact General Replace candidate.</summary>
        [Fact]
        public void GeneralReplaceReportsDeclaredDpMappingGap()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection selection) =
                InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
            IcRuleCatalog catalog = Comparison.Products.Catalog;

            IcRuleRouteComparisonResult comparison = Comparison.CompareSelection(catalog, Comparison.RouteIdentity(route.RouteId), route, selection);

            Assert.True(comparison.Compared, comparison.Detail);
            Assert.True(comparison.Status == "PASS", comparison.Detail);
        }

        /// <summary>Both General Merge paths reject ReplaceRange rather than silently lowering a different operation.</summary>
        [Fact]
        public void GeneralMergeCompilersRejectReplaceMapping()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection("NT51926", "logical-output");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, selection.Binding, selection.Facts)).Value;
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(0, 2));

            V2CompositionPlanCompileResult old = Comparison.CompileGeneralMergeProduct(route.IcId, 4, mapping);
            IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
                new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 2)], [mapping], []));

            Assert.Null(old.CompiledComposition);
            Assert.Contains(old.Issues, static issue => issue.Code == "profile.v2.logical.mapping-invalid");
            Assert.Equal("profile.v2.logical.mapping-invalid",
                Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error.Subject);
        }

        /// <summary>Both General Replace paths retain the refusal to write TP without an approved refresh stage.</summary>
        [Fact]
        public void GeneralReplaceCompilersRejectTpMappingWithoutRefresh()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection selection) =
                InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, selection.Binding, selection.Facts)).Value;
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange,
                new ByteRange(rule.Layout.Regions["normal-ctrlram"].Range.Start, 2));

            V2CompositionPlanCompileResult old = Comparison.CompileGeneralReplaceProduct(route.IcId, 0x40000,
                [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]);
            IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
                new IcRuleCompileRequest([new IcResolvedInput("reference", "reference-base", 0x40000),
                    new IcResolvedInput("source-1", "source", 2)], [mapping], []));

            Assert.Null(old.CompiledComposition);
            Assert.Equal(mapping.MappingId,
                Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error.Subject);
        }
    }

    private static (IcRuleInventoryRoute Route, IcRuleInventorySelection Selection) InventorySelection(string icId, string layoutId)
    {
        return IcRuleRouteComparisonFixture.LoadRoutes().Where(route => route.IcId == icId)
            .SelectMany(static route => route.Selections.Select(selection => (Route: route, Selection: selection)))
            .First(item => item.Selection.Layout == layoutId);
    }

    private CapabilityRouteIdentity RouteIdentity(string routeId)
    {
        return products.Policy.Routes
            .First(route => route.Identity.RouteId == routeId).Identity;
    }

    private Dictionary<string, IcRuleRouteComparisonResult[]> NonPassSnapshot()
    {
        IcRuleCatalog catalog = products.Catalog;
        Dictionary<string, CapabilityRouteIdentity> identities =
            products.Policy.Routes
                .ToDictionary(static route => route.Identity.RouteId, static route => route.Identity, StringComparer.Ordinal);
        Dictionary<string, (string Status, string Reason)> expected = ExpectedNonPassRows();
        return IcRuleRouteComparisonFixture.LoadRoutes().SelectMany(route => route.Selections.Select(selection =>
            (Key: expected.ContainsKey(IcRuleRouteComparisonFixture.SelectionKey(route, selection))
                ? IcRuleRouteComparisonFixture.SelectionKey(route, selection) : route.RouteId,
             Result: CompareSelection(catalog, identities[route.RouteId], route, selection)))
            .DefaultIfEmpty((Key: route.RouteId,
                Result: new IcRuleRouteComparisonResult("BLOCKED", false, "no owner-inventory selections"))))
            .Where(static item => item.Result.Status != "PASS")
            .GroupBy(static item => item.Key, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.Select(static item => item.Result).ToArray(), StringComparer.Ordinal);
    }

    private static void AssertNonPassSnapshot(Dictionary<string, (string Status, string Reason)> expected,
        Dictionary<string, IcRuleRouteComparisonResult[]> actual)
    {
        string[] changed = [.. expected.Keys.Except(actual.Keys).Select(static key => $"now PASS: {key}"),
            .. actual.Keys.Except(expected.Keys).Select(key => $"new non-PASS: {key} {actual[key][0].Detail}")];
        Assert.True(changed.Length == 0, string.Join(Environment.NewLine, changed));
        Assert.All(actual, pair => Assert.All(pair.Value, result =>
        {
            Assert.Equal(expected[pair.Key].Status, result.Status);
            Assert.Equal(expected[pair.Key].Reason, result.Detail);
        }));
    }

    private static Dictionary<string, (string Status, string Reason)> ExpectedNonPassRows()
    {
        Dictionary<string, (string Status, string Reason)> rows = new(StringComparer.Ordinal);
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes)
        {
            if (NeutralPlanComparison.StandardOverlayCapacity(route.Identity.RouteId) is { } length)
            {
                rows.Add(route.Identity.RouteId, ("DIFF", string.Join("; ",
                    NeutralPlanComparison.StandardOverlayDifferences(length).Select(static difference =>
                        $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}"))));
            }
        }
        rows.Add(LdcAbWithDpKey, ("BLOCKED", LdcAbLegacyBlocker));
        rows.Add(LdcAbWithoutDpWithLdcKey, ("BLOCKED", LdcAbLegacyBlocker));
        Assert.Equal(8, rows.Count);
        return rows;
    }
}
