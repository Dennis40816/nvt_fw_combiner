// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires a real V2 compile for every restored inventory selection before accepting its facts.</summary>
public sealed partial class IcRestoredRouteV2EvidenceTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    /// <summary>Every listed change must still alter its exact frozen selection rather than silently becoming a no-op.</summary>
    [Theory]
    [MemberData(nameof(RestoredSelectionCases))]
    public void ListedChangeStillAppliesToTheFrozenCopy(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        string routeId = key.Split('|')[0];
        IcRuleInventoryRoute frozen = Assert.Single(IcRuleRouteComparisonFixture.LoadFrozenRoutes(), route => route.RouteId == routeId);

        IcRuleInventoryRoute reviewed = ApplyReviewedSelections(frozen);
        IcRuleInventorySelection changed = Assert.Single(reviewed.Selections,
            selection => IcRuleRouteComparisonFixture.SelectionKey(reviewed, selection) == key);

        Assert.DoesNotContain(frozen.Selections, selection => selection.File == changed.File &&
            selection.Binding == changed.Binding && selection.Layout == changed.Layout && selection.Plan == changed.Plan &&
            selection.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .SequenceEqual(changed.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal)));
    }

    /// <summary>An already-applied change fails closed instead of making the reviewed list stale.</summary>
    [Fact]
    public void ReviewedChangesRejectAnAlreadyUpdatedFrozenRoute()
    {
        string[] routeIds = [.. ReviewedSelectionKeys.Select(static key => key.Split('|')[0]).Distinct(StringComparer.Ordinal)];
        IcRuleInventoryRoute[] frozen = [.. IcRuleRouteComparisonFixture.LoadFrozenRoutes()
            .Where(route => routeIds.Contains(route.RouteId, StringComparer.Ordinal))];

        Assert.Equal(20, frozen.Length);
        Assert.All(frozen, static route => Assert.ThrowsAny<Xunit.Sdk.XunitException>(
            () => ApplyReviewedSelections(ApplyReviewedSelections(route))));
    }

    /// <summary>The three accepted optional-LDC additions cannot silently accept an already updated frozen route.</summary>
    [Theory]
    [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k")]
    [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k")]
    [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k")]
    public void ReviewedLdcAdditionsRejectAnAlreadyUpdatedFrozenRoute(string routeId)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        IcRuleInventoryRoute frozen = Assert.Single(IcRuleRouteComparisonFixture.LoadFrozenRoutes(), route => route.RouteId == routeId);

        IcRuleInventoryRoute reviewed = ApplyReviewedSelections(frozen);

        Assert.Equal(2, reviewed.Selections.Length);
        Assert.Equal(ReviewedLdcPlan(routeId), reviewed.Selections[0].Plan);
        ImmutableDictionary<string, IcFactValue> selected = reviewed.Selections[0].Facts.Add("ldc-input", IcFactValue.String("selected"));
        Assert.Equal(routeId.EndsWith("-256k", StringComparison.Ordinal)
            ? selected : selected.Add("tp-ic-count", IcFactValue.Integer(1)), reviewed.Selections[1].Facts);
        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => ApplyReviewedSelections(reviewed));
    }

    /// <summary>Each explicit selection must retain its complete independent facts and reach both real compilers.</summary>
    [Theory]
    [MemberData(nameof(RestoredSelectionCases))]
    public void RestoredSelectionCompilesThroughV2WithTheSameFacts(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = Assert.Single(
            IcRuleRouteComparisonFixture.LoadIndependentRoutes().SelectMany(route => route.Selections.Select(selection => (route, selection))),
            item => IcRuleRouteComparisonFixture.SelectionKey(item.route, item.selection) == key);
        IcPublishedRoute publication = Assert.Single(products.Catalog.PublishedRoutes, candidate => candidate.RouteId == route.RouteId);
        IcCatalogSelectionDeclaration actual = Assert.Single(publication.Publication.Selections, candidate =>
            IcRuleRouteComparisonFixture.MatchesSelection(candidate, selection.Binding, selection.Layout, selection.Plan, selection.Facts));
        Assert.Equal(selection.File, actual.SourcePath);
        Assert.Equal(selection.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal),
            actual.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal));
        CapabilityRouteIdentity identity = Assert.Single(products.Policy.Routes, candidate => candidate.Identity.RouteId == route.RouteId).Identity;
        using IcRuleRouteComparisonTests comparison = new(output, products);

        IcRuleRouteComparisonTests.IcRuleRouteComparisonResult result = comparison.CompareSelection(
            products.Catalog, identity, route, selection);

        Assert.True(result.Compared, result.Detail);
        Assert.True(result.Status == "PASS", result.Detail);
        Assert.NotNull(result.V2PlanFingerprint);
        AssertGeneralFillRequest(route, selection);
        output.WriteLine($"PROVEN | {key} | V2={result.V2PlanFingerprint} | " + string.Join("; ", selection.Facts
            .OrderBy(static pair => pair.Key, StringComparer.Ordinal).Select(static pair => $"{pair.Key}={pair.Value.Kind}:{pair.Value.Text}")));
    }

    private static void AssertGeneralFillRequest(IcRuleInventoryRoute route, IcRuleInventorySelection selection)
    {
        if (route.Workflow != ExperienceIds.GeneralMerge)
        {
            return;
        }

        // CompareGeneral's shared request uses capacity four and fill zero. Compile
        // the independent typed fact as well, so an ignored fill fact cannot pass.
        Assert.Equal(IcFactValue.Integer(0), selection.Facts["setting.requested-fill-byte"]);
        Assert.Equal(IcFactValue.String("0x4"), selection.Facts["setting.requested-output-length"]);
        GeneralMergeV2CandidateRegistration registration = BuiltInV2RegistrationRegistry.GeneralMergeByIc[route.IcId];
        byte fill = checked((byte)IcRuleSelector.ParseInteger(selection.Facts["setting.requested-fill-byte"]));
        V2CompositionPlanCompileResult result = registration.Bundle.CompileLogicalOutput(
            registration.ProfileId, registration.ProfileVersion, route.IcId,
            new V2LogicalOutputCompileRequest(new GeneralMergeOutputInitializer(4, fill),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)],
                [IcRuleRouteComparisonTests.GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))]));
        Assert.True(result.IsCompiled, string.Join("; ", result.Issues));
    }
}
