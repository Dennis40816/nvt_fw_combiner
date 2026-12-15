// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires a real V2 compile for every restored inventory selection before accepting its facts.</summary>
public sealed partial class IcRestoredRouteV2EvidenceTests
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

}
