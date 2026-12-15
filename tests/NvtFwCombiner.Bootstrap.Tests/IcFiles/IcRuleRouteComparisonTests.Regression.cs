// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins route dispositions and guards the repaired comparison-fixture selections.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {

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

}
