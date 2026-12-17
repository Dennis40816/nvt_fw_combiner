// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Names each of the twenty-four changed selections explicitly, without a pattern allowance.</summary>
public sealed partial class IcRestoredRouteV2EvidenceTests
{
    /// <summary>Gets ten fill facts, six omitted-DP selections and eight selected-bank additions.</summary>
    public static TheoryData<string> RestoredSelectionCases()
    {
        Assert.Equal(24, ReviewedSelectionKeys.Length);
        Assert.Equal(24, ReviewedSelectionKeys.Distinct(StringComparer.Ordinal).Count());
        return [.. ReviewedSelectionKeys];
    }

    internal static ImmutableArray<string> ReviewedSelectionKeys =>
    [
        "route-7-nt51917-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51919-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k|nt51919-ab-merge-alias@nt51919-ab-merge-512k|nt51919-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input",
        "route-7-nt51923-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51926-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51927-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51928-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51929-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k|nt51929-ab-merge@nt51929-ab-merge-512k|nt51929-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input",
        "route-7-nt51932-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k|nt51932-ab-merge@nt51932-ab-merge-512k|nt51932-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input",
        "route-7-nt51950-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k|ab-replace@nt51950-ab-merge-512k@1-ic|nt51950-ab-merge-512k-ab-replace-banks-a|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-a",
        "route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k|ab-replace@nt51950-ab-merge-512k@1-ic|nt51950-ab-merge-512k-ab-replace-banks-b-and-both|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-b-and-both|setting.banks=b",
        "route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k|ab-replace@nt51950-ab-merge-1024k@2-ic|nt51950-ab-merge-1024k-ab-replace-banks-a|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-a",
        "route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k|ab-replace@nt51950-ab-merge-1024k@2-ic|nt51950-ab-merge-1024k-ab-replace-banks-b-and-both|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-b-and-both|setting.banks=b",
        "route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks|without=dp-ab-input",
        "route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks|without=dp-ab-input",
        "route-7-nt51951-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output",
        "route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k|ab-replace@nt51951-ab-merge-1024k@1-ic|nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-a|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-a",
        "route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k|ab-replace@nt51951-ab-merge-1024k@1-ic|nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-b-and-both|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-b-and-both|setting.banks=b",
        "route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k|ab-replace@nt51951-ab-merge-1024k@2-ic|nt51951-ab-merge-1024k-ab-replace-ic-count2-banks-a|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-a",
        "route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k|ab-replace@nt51951-ab-merge-1024k@2-ic|nt51951-ab-merge-1024k-ab-replace-ic-count2-banks-b-and-both|ab-replace-for-nt51950-ab-merge-512k-ab-replace-banks-b-and-both|setting.banks=b",
        "route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|without=dp-ab-input",
    ];

    // 256k keeps the 1.2.1 whole-file LDC overlay under its own plan id; 512k/1024k paste map windows.
    internal static string ReviewedLdcPlan(string routeId)
    {
        return routeId == "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k"
            ? "standard-merge-for-nt51951-256k-with-ldc" : "standard-merge-for-nt51951-with-ldc";
    }

    internal static IcRuleInventoryRoute ApplyReviewedSelections(IcRuleInventoryRoute route)
    {
        foreach (string key in ReviewedSelectionKeys)
        {
            string[] parts = key.Split('|');
            if (parts[0] != route.RouteId)
            {
                continue;
            }

            if (route.Workflow == "customized-merge")
            {
                IcRuleInventorySelection seed = Assert.Single(route.Selections,
                    selection => IcRuleRouteComparisonFixture.SelectionKey(route, selection) == key);
                Assert.False(seed.Facts.ContainsKey("setting.requested-fill-byte"), key);
                route = route with
                {
                    Selections = route.Selections.Replace(seed, seed with
                    {
                        Facts = seed.Facts.Add("setting.requested-fill-byte", IcFactValue.Integer(255)),
                    }),
                };
                continue;
            }

            Assert.DoesNotContain(route.Selections,
                selection => IcRuleRouteComparisonFixture.SelectionKey(route, selection) == key);
            IcRuleInventorySelection original = parts[^1] == "without=dp-ab-input"
                ? Assert.Single(route.Selections, selection => selection.Binding == parts[1] &&
                    selection.Layout == parts[2] && selection.Plan == parts[3] && selection.Facts.ContainsKey("dp-ab-input"))
                : Assert.Single(route.Selections, static selection => selection.Facts["setting.banks"].Text == "both");
            IcRuleInventorySelection addition = original with
            {
                Binding = parts[1],
                Layout = parts[2],
                Plan = parts[3],
                Facts = parts[^1] == "without=dp-ab-input" ? original.Facts.Remove("dp-ab-input")
                    : original.Facts.SetItem("setting.banks", IcFactValue.String(parts.Length == 5 ? "b" : "a")),
            };
            route = route with { Selections = route.Selections.Add(addition) };
            Assert.Equal(key, IcRuleRouteComparisonFixture.SelectionKey(route, addition));
        }

        if (route.RouteId == "route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k")
        {
            Assert.DoesNotContain(route.Selections, static selection => selection.Facts.ContainsKey("ldc-input"));
            return route with
            {
                Selections = [.. route.Selections, .. route.Selections
                    .Where(static selection => !selection.Binding.Contains("@format=desay", StringComparison.Ordinal))
                    .Select(static selection => selection with
                    {
                        Facts = selection.Facts.Add("ldc-input", IcFactValue.String("selected"))
                            .Add("tp-ic-count", IcFactValue.Integer(1)),
                    })],
            };
        }

        if (route.RouteId is not (
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k" or
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k" or
            "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k"))
        {
            return route;
        }
        // The accepted size-independent rule adds one optional source to each frozen Standard selection.
        // 512k and 1024k also read the TP IC count that chooses the paste windows; 256k does not.
        IcRuleInventorySelection standard = Assert.Single(route.Selections) with { Plan = ReviewedLdcPlan(route.RouteId) };
        ImmutableDictionary<string, IcFactValue> ldcFacts = standard.Facts.Add("ldc-input", IcFactValue.String("selected"));
        if (ReviewedLdcPlan(route.RouteId) == "standard-merge-for-nt51951-with-ldc")
        {
            ldcFacts = ldcFacts.Add("tp-ic-count", IcFactValue.Integer(1));
        }

        return route with
        {
            Selections = [standard, standard with { Facts = ldcFacts }],
        };
    }
}
