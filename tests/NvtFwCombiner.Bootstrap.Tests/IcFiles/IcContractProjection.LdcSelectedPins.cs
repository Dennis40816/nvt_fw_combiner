// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins the accepted optional-LDC input contract and its exact source/physical view differences.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcSelected512Key = "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc|with=ldc-input";
    private const string LdcSelected1024Key = "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k|nt51951-standard-merge-1024k|standard-merge-for-nt51951-with-ldc|with=ldc-input";

    // These are contract differences from the frozen no-LDC V2 baseline, not firmware byte differences.
    // The independent byte oracle, input-bound refusals and complete runtime comparisons remain separate gates.
    private static PlanDifference[] ExpectedSelectedLdcDifferences(int capacity)
    {
        PlanDifference[] inputs =
        [
            new("InputContract.SelectionGroups.Count", "0", "1"),
            new("InputContract.Slots.Count", "2", "3"),
            new("InputContract.Slots[1].ArtifactClass", "TpFirmware", "Auxiliary"),
            new("InputContract.Slots[1].Role", "tp", "ldc"),
            new("InputContract.Slots[1].SlotId", "tp-input", "ldc-input"),
            new("InputContract.SpaceBindings.Count", "2", "3"),
            new("InputContract.SpaceBindings[1].AddressSpaceId", "tp-input", "ldc-input"),
            new("InputContract.SpaceBindings[1].SlotId", "tp-input", "ldc-input"),
        ];
        return
        [
            .. inputs,
            LdcPasteAccessReason,
            new("RegionAccessContract.ResolvedViews.Count", "5", "6"),
            new("RegionAccessContract.ResolvedViews[3].AddressSpaceId", "output-image", "ldc-input"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].Kind", "Code", "Unmapped"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].Owner", "Tp", "Unknown"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].Range.EndExclusive", "225280", capacity == 524288 ? "524288" : "1048576"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].Range.Length", "184320", capacity == 524288 ? "294912" : "819200"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].Range.Start", "40960", "229376"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].RegionId", "tp-overlay", "unmapped-suffix"),
            new("RegionAccessContract.ResolvedViews[3].GoverningRegionChain[1].WriteConstraint", "WholeRegion", "Forbidden"),
            new("RegionAccessContract.ResolvedViews[3].Range.EndExclusive", "225280", "385024"),
            new("RegionAccessContract.ResolvedViews[3].Range.Length", "184320", "118784"),
            new("RegionAccessContract.ResolvedViews[3].Range.Start", "40960", "266240"),
            new("RegionAccessContract.ResolvedViews[3].ViewId", "tp-overlay-output", "ldc-source"),
            new("RegionAccessContract.ResolvedViews[4].AddressSpaceId", "tp-input", "output-image"),
            new("RegionAccessContract.ResolvedViews[4].ViewId", "tp-overlay-source", "tp-overlay-output"),
        ];
    }

    /// <summary>Runs comparison cases through the existing shared comparison owner.</summary>
    public sealed partial class Group03
    {
        /// <summary>Every selected-LDC contract difference retains its exact path and both values.</summary>
        [Theory]
        [InlineData(LdcSelected512Key)]
        [InlineData(LdcSelected1024Key)]
        public void SelectedLdcContractPinsRejectAnyChangedCoordinate(string key)
        {
            ArgumentNullException.ThrowIfNull(key);
            ImmutableArray<PlanDifference> approved = [.. ExpectedLdcDifferences(key)];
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
    }
}
