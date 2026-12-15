// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins the exact declaration differences approved for NT51951 without opening publication.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcPublication256Key = "Publication|route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k";
    private const string LdcPublication512Key = "Publication|route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k";
    private const string LdcPublication1024Key = "Publication|route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k";
    private const string LdcPublicationAbKey = "Publication|route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k";
    private const string LdcAbWithoutDpKey = "route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|without=dp-ab-input";

    private const string LdcPaste256Route = "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k";
    private const string LdcPaste512Route = "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k";
    private const string LdcPaste1024Route = "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k";

    // Owner decision 2026-12-15 (Standard Merge DP base, TP and LDC replace): the NT51951 512k/1024k plan copies the
    // whole DP, overwrites TP, then overwrites the optional primary LDC windows without conflict errors, with or
    // without a selected LDC, so its access requirement states that plan instead of the V2 overlay-only text.
    internal static readonly PlanDifference LdcPasteAccessReason = new("RegionAccessContract.Requirements[0].Reason",
        "Owner-approved DP Perspective merge writes the full DP container, then the declared TP overlay only.",
        "Copy the whole DP, overwrite TP [0xA000, 0x37000), then overwrite optional primary LDC windows at the same flash addresses " +
        "without conflict errors or warnings; the 0x37000 page stays DP.");

    // Owner decision 2026-12-15: every NT51950/NT51951 Standard Merge plan without an LDC paste (including the NT51951 256k
    // exclusive plan) states that the TP replaces its declared range over the DP base instead of the V2 overlay text.
    internal static readonly PlanDifference ReplaceTpAccessReason = new("RegionAccessContract.Requirements[0].Reason",
        "Owner-approved DP Perspective merge writes the full DP container, then the declared TP overlay only.",
        "Owner-approved DP Perspective merge writes the full DP container, then replaces only the declared TP range.");

    private static PlanDifference[] LdcPasteAccessDifferences(string routeId)
    {
        return routeId switch
        {
            LdcPaste512Route or LdcPaste1024Route => [LdcPasteAccessReason],
            LdcPaste256Route => [ReplaceTpAccessReason],
            _ when routeId.StartsWith("route-7-nt51950-14-standard-merge-", StringComparison.Ordinal) => [ReplaceTpAccessReason],
            _ => [],
        };
    }

    private static PlanDifference[] ExpectedLdcDifferences(string key)
    {
        // Owner decisions 2026-12-02/03: exact routes, paths and before/after values only.
        return key switch
        {
            LdcPublication256Key or LdcPublication512Key or LdcPublication1024Key or LdcPublicationAbKey =>
                [new PlanDifference("Publication.SemanticBindingIds.ICOnly", "", "ldc-input")],
            LdcAbWithoutDpKey + "|with=ldc-input" => ExpectedSelectedAbLdcDifferences(false),
            "route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|with=ldc-input" => ExpectedSelectedAbLdcDifferences(true),
            LdcAbWithoutDpKey =>
                [new PlanDifference("InputContract.SelectionGroups.Count", "1", "2")],
            LdcSelected256Key => ExpectedSelectedLdcDifferences(262144),
            LdcSelected512Key => ExpectedSelectedLdcDifferences(524288),
            LdcSelected1024Key => ExpectedSelectedLdcDifferences(1048576),
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k|nt51951-standard-merge-256k|standard-merge-for-nt51951-256k-with-ldc" =>
                [new PlanDifference("InputContract.SelectionGroups.Count", "0", "1"), ReplaceTpAccessReason],
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-256k|nt51950-standard-merge-256k|standard-merge-for-nt51950-standard-merge-256k" or
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-512k|nt51950-standard-merge-512k|standard-merge-for-nt51950-standard-merge-256k" or
            "route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-1024k|nt51950-standard-merge-1024k|standard-merge-for-nt51950-standard-merge-256k" =>
                [ReplaceTpAccessReason],
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc" =>
                [new PlanDifference("InputContract.SelectionGroups.Count", "0", "1"), LdcPasteAccessReason],
            "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k|nt51951-standard-merge-1024k|standard-merge-for-nt51951-with-ldc" =>
                [new PlanDifference("InputContract.SelectionGroups.Count", "0", "1"), LdcPasteAccessReason],
            "route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks" =>
                [new PlanDifference("InputContract.SelectionGroups.Count", "1", "2")],
            "route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k" =>
                [new PlanDifference("Physical.BankReference.LayoutComposition.InputContract.SelectionGroups.Count", "1", "2")],
            "route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k" =>
                [new PlanDifference("Physical.BankReference.LayoutComposition.InputContract.SelectionGroups.Count", "1", "2")],
            "/routes/route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k/selections/nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k/nt51951-standard-merge-256k/input-slots" or
            "/routes/route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k/selections/nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k/nt51951-standard-merge-512k/input-slots" =>
                [new PlanDifference(key, "[\"dp-input\",\"tp-input\"]", "[\"dp-input\",\"tp-input\",\"ldc-input\"]")],
            "/routes/route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k/selections/nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k/nt51951-standard-merge-1024k/input-slots" =>
                [new PlanDifference(key, "[\"dp-input\",\"tp-input\"]", "[\"dp-input\",\"tp-input\",\"ldc-input\"]")],
            "/routes/route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k/selections/nt51951-ab-merge@nt51951-ab-merge-1024k/nt51951-ab-merge-1024k-ab-merge-ic-count1-banks/input-slots" =>
                [new PlanDifference(key, "[\"dp-ab-input\",\"tp-a-input\",\"tp-b-input\"]",
                    "[\"dp-ab-input\",\"tp-a-input\",\"tp-b-input\",\"ldc-input\"]")],
            _ => [],
        };
    }

    private static PlanDifference[] ExpectedSelectedAbLdcDifferences(bool includeDp)
    {
        int index = includeDp ? 1 : 0;
        return
        [
            new("InputContract.SelectionGroups.Count", "1", "2"),
            new("InputContract.Slots.Count", includeDp ? "3" : "2", includeDp ? "4" : "3"),
            new($"InputContract.Slots[{index}].ArtifactClass", "TpFirmware", "Auxiliary"),
            new($"InputContract.Slots[{index}].Role", "tp-a", "ldc"),
            new($"InputContract.Slots[{index}].SlotId", "tp-a-input", "ldc-input"),
            new($"InputContract.Slots[{index + 1}].Role", "tp-b", "tp-a"),
            new($"InputContract.Slots[{index + 1}].SlotId", "tp-b-input", "tp-a-input"),
            new("InputContract.SpaceBindings.Count", includeDp ? "3" : "2", includeDp ? "4" : "3"),
            new($"InputContract.SpaceBindings[{index}].AddressSpaceId", "tp-a-input", "ldc-input"),
            new($"InputContract.SpaceBindings[{index}].SlotId", "tp-a-input", "ldc-input"),
            new($"InputContract.SpaceBindings[{index + 1}].AddressSpaceId", "tp-b-input", "tp-a-input"),
            new($"InputContract.SpaceBindings[{index + 1}].SlotId", "tp-b-input", "tp-a-input"),
        ];
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>A count pin cannot admit another count, a new field difference, or another route.</summary>
        [Theory]
        [InlineData("InputContract.SelectionGroups.Count", "0", "2")]
        [InlineData("InputContract.Slots.Count", "2", "3")]
        [InlineData("InputContract.SpaceBindings.Count", "2", "3")]
        [InlineData("InputContract.SelectionGroups[0].MaximumSelected", "0", "1")]
        public void LdcDifferencePinRejectsUnapprovedValues(string path, string before, string after)
        {
            const string key = "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc";
            ImmutableArray<PlanDifference> changed = [new PlanDifference(path, before, after)];

            Assert.False(MatchesExpectedDifferences(key, changed));
            ImmutableArray<PlanDifference> additional = [.. ExpectedLdcDifferences(key), .. changed];
            Assert.False(MatchesExpectedDifferences(key, additional));
            Assert.Empty(ExpectedLdcDifferences(key + "-undeclared"));
        }
    }
}
