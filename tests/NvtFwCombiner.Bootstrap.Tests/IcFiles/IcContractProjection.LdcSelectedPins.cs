// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins the accepted optional-LDC input contract and its exact source/physical view differences.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcSelected512Key = "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc|with=ldc-input";

    // These are contract differences from the frozen no-LDC V2 baseline, not firmware byte differences.
    // The independent byte oracle, input-bound refusals and complete runtime comparisons remain separate gates.
    private static PlanDifference[] ExpectedSelectedLdcDifferences()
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
        return inputs;
    }

    /// <summary>Runs comparison cases through the existing shared comparison owner.</summary>
    public sealed partial class Group03
    {
        /// <summary>Every selected-LDC contract difference retains its exact path and both values.</summary>
        [Theory]
        [InlineData(LdcSelected512Key)]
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
