// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Names the exact differences caused by the NT51950 and NT51951 Standard overlay decision.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    // Owner decision 2026-12-09: one Standard Merge route per IC; these four capacity routes stay retired.
    internal static readonly string[] RetiredStandardRouteIds =
    [
        "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k",
        "route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k",
        "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k",
        "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k",
    ];

    // Owner decision 2026-12-09: the remaining Standard overlay route of each IC has no length limit,
    // so its DP input no longer names one expected outer length. Every other slot keeps no difference.
    internal static readonly string[] OverlayStandardRouteIds =
    [
        "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k",
        "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k",
    ];

    internal static string NamingProposalKey(string routeId)
    {
        return "naming-proposal|" + routeId;
    }

    internal static string InputSlotStatusKey(string routeId, string addressSpaceId)
    {
        return "input-slot-status|" + routeId + "|" + addressSpaceId;
    }

    private static PlanDifference[] ExpectedRetiredStandardDifferences(string key)
    {
        if (OverlayStandardRouteIds.Any(routeId => key == NamingProposalKey(routeId)))
        {
            return
            [
                new("Proposal.Confirmation.Inputs[0].ExpectedLengths.Count", "1", "0"),
                new("Proposal.Confirmation.Inputs[0].Inspection.ExpectedOuterLengths.Count", "1", "0"),
            ];
        }
        if (OverlayStandardRouteIds.Any(routeId => key == InputSlotStatusKey(routeId, CompositionAddressSpaceIds.DpInput)))
        {
            return [new("Inspection.InputSlotStatus.Inspection.ExpectedOuterLengths.Count", "1", "0")];
        }
        if (key != "/routes")
        {
            return [];
        }

        // Before: the frozen V2 route set. After: the same ordered set without exactly the four retired routes.
        string[] before = [.. CanonicalCapabilityCatalogMigrationTests.LoadV2Policy().Routes
            .Select(static route => route.Identity.RouteId).Order(StringComparer.Ordinal)];
        Assert.All(RetiredStandardRouteIds, retired => Assert.Contains(retired, before));
        string[] after = [.. before.Where(static routeId => !RetiredStandardRouteIds.Contains(routeId, StringComparer.Ordinal))];
        return [new PlanDifference(key, JsonSerializer.Serialize(before), JsonSerializer.Serialize(after))];
    }

    /// <summary>Runs comparison cases through the existing shared comparison owner.</summary>
    public sealed partial class Group03
    {
        /// <summary>Every overlay length difference keeps its exact path, both values and its single DP slot.</summary>
        [Theory]
        [InlineData("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k")]
        [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k")]
        public void OverlayLengthPinsRejectAnyChangedCoordinate(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            string[] keys = [NamingProposalKey(routeId), InputSlotStatusKey(routeId, CompositionAddressSpaceIds.DpInput)];
            foreach (string key in keys)
            {
                ImmutableArray<PlanDifference> approved = [.. ExpectedRetiredStandardDifferences(key)];
                Assert.NotEmpty(approved);
                Assert.True(MatchesExpectedDifferences(key, approved));
                foreach ((PlanDifference difference, int index) in approved.Select(static (difference, index) => (difference, index)))
                {
                    Assert.False(MatchesExpectedDifferences(key, approved.SetItem(index, difference with { Path = difference.Path + ".changed" })));
                    Assert.False(MatchesExpectedDifferences(key, approved.SetItem(index, difference with { Expected = difference.Expected + "changed" })));
                    Assert.False(MatchesExpectedDifferences(key, approved.SetItem(index, difference with { Actual = difference.Actual + "changed" })));
                    Assert.False(MatchesExpectedDifferences(key, approved.RemoveAt(index)));
                }
                Assert.False(MatchesExpectedDifferences(key, [.. approved, approved[0]]));
                Assert.False(MatchesExpectedDifferences(key + "-undeclared", approved));
            }
            // The TP slot and the retired capacity routes declare no length difference.
            Assert.True(MatchesExpectedDifferences(InputSlotStatusKey(routeId, CompositionAddressSpaceIds.TpInput), []));
            Assert.All(RetiredStandardRouteIds, retired => Assert.Empty(ExpectedRetiredStandardDifferences(NamingProposalKey(retired))));
        }
    }
}
