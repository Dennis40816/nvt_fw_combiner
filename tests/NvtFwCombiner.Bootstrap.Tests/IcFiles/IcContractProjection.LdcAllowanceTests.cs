// Copyright (c) 2026. All rights reserved.

using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises each coordinate of the approved differences through the shared comparison owner.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcBankSingleRoute = "route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k";
    private const string LdcBankCascadeRoute = "route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k";
    private const string LdcSlots256Path = "/routes/route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k/selections/nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k/nt51951-standard-merge-256k/input-slots";
    private const string LdcSlots512Path = "/routes/route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k/selections/nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k/nt51951-standard-merge-512k/input-slots";
    private const string LdcSlots1024Path = "/routes/route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k/selections/nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k/nt51951-standard-merge-1024k/input-slots";

    private const string LdcSlotsAb1024Path = "/routes/route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k/selections/nt51951-ab-merge@nt51951-ab-merge-1024k/nt51951-ab-merge-1024k-ab-merge-ic-count1-banks/input-slots";

    /// <summary>Changes exactly one coordinate, including ordering and extra list elements.</summary>
    public static TheoryData<string, string, string, string, string, string> LdcAllowanceCounterexamples()
    {
        TheoryData<string, string, string, string, string, string> cases = [];
        string[] keys = [LdcBankSingleRoute, LdcBankCascadeRoute, LdcSlots256Path, LdcSlots512Path, LdcSlots1024Path, LdcSlotsAb1024Path,
            LdcPublication256Key, LdcPublication512Key, LdcPublication1024Key, LdcPublicationAbKey, LdcAbWithoutDpKey];
        foreach (string key in keys)
        {
            PlanDifference approved = Assert.Single(ExpectedLdcDifferences(key));
            cases.Add(key, key.Replace("nt51951", "nt51950", StringComparison.Ordinal), approved.Path,
                approved.Expected!, approved.Actual!, "route");
            cases.Add(key, key, approved.Path + ".OtherField", approved.Expected!, approved.Actual!, "field");
            cases.Add(key, key, approved.Path, "0", approved.Actual!, "old");
            cases.Add(key, key, approved.Path, approved.Expected!, "3", "new");
            if (key is LdcPublication256Key or LdcPublication512Key or LdcPublication1024Key or LdcPublicationAbKey)
            {
                cases.Add(key, key, approved.Path, approved.Expected!, "tp-input", "new");
                cases.Add(key, key, approved.Path, approved.Expected!, "ldc-input, extra-input", "new");
            }
            if (key is LdcSlots256Path or LdcSlots512Path or LdcSlots1024Path)
            {
                cases.Add(key, key, approved.Path, "[\"tp-input\",\"dp-input\"]", approved.Actual!, "old");
                cases.Add(key, key, approved.Path, approved.Expected!, "[\"tp-input\",\"dp-input\",\"ldc-input\"]", "new");
                cases.Add(key, key, approved.Path, approved.Expected!, "[\"dp-input\",\"tp-input\",\"ldc-input\",\"extra\"]", "new");
            }
            else if (key == LdcSlotsAb1024Path)
            {
                cases.Add(key, key, approved.Path, "[\"tp-a-input\",\"dp-ab-input\",\"tp-b-input\"]", approved.Actual!, "old");
                cases.Add(key, key, approved.Path, approved.Expected!,
                    "[\"tp-a-input\",\"dp-ab-input\",\"tp-b-input\",\"ldc-input\"]", "new");
                cases.Add(key, key, approved.Path, approved.Expected!,
                    "[\"dp-ab-input\",\"tp-a-input\",\"tp-b-input\",\"ldc-input\",\"extra\"]", "new");
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Each negative control detects its guard; erasing only that coordinate defeats the control.</summary>
        [Theory]
        [MemberData(nameof(LdcAllowanceCounterexamples), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void LdcAllowanceRejectsChangedCoordinatesAndDetectsErasedGuards(
            string key, string changedKey, string path, string before, string after, string guard)
        {
            PlanDifference changed = new(path, before, after);
            PlanDifference approved = Assert.Single(ExpectedLdcDifferences(key));

            Assert.False(MatchesExpectedDifferences(changedKey, [changed]));

            // Model removing one comparison coordinate by erasing only that mutation.
            // The same rejection assertion must now fail; no second matcher is used.
            string erasedKey = guard == "route" ? key : changedKey;
            PlanDifference erased = guard switch
            {
                "route" => changed,
                "field" => changed with { Path = approved.Path },
                "old" => changed with { Expected = approved.Expected },
                "new" => changed with { Actual = approved.Actual },
                _ => throw new InvalidOperationException("Unknown comparison coordinate."),
            };
            _ = Assert.ThrowsAny<XunitException>(() => Assert.False(MatchesExpectedDifferences(erasedKey, [erased])));
        }

        /// <summary>A declared allowance requires the complete singleton difference, with no missing or extra difference.</summary>
        [Theory]
        [InlineData(LdcBankSingleRoute)]
        [InlineData(LdcBankCascadeRoute)]
        [InlineData(LdcSlots256Path)]
        [InlineData(LdcSlots512Path)]
        [InlineData(LdcSlots1024Path)]
        [InlineData(LdcSlotsAb1024Path)]
        [InlineData(LdcPublication512Key)]
        [InlineData(LdcPublication256Key)]
        [InlineData(LdcPublication1024Key)]
        [InlineData(LdcPublicationAbKey)]
        [InlineData(LdcAbWithoutDpKey)]
        public void LdcAllowanceRequiresExactlyTheApprovedDifference(string key)
        {
            PlanDifference approved = Assert.Single(ExpectedLdcDifferences(key));

            Assert.True(MatchesExpectedDifferences(key, [approved]));
            Assert.False(MatchesExpectedDifferences(key, []));
            Assert.False(MatchesExpectedDifferences(key, [approved, approved]));
            Assert.False(MatchesExpectedDifferences(key, [approved, new PlanDifference("OtherField", "1", "2")]));
        }
    }
}
