// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Names exact naming differences independently of the input/access/bank lane pins.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    // Every original missing-token selection is named explicitly. No prefix,
    // wildcard, first-difference waiver or value obtained from actual output.
    private static Dictionary<string, string> NamingSelections => new(StringComparer.Ordinal)
    {
        ["route-7-nt51917-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51917-customized-merge.bin",
        ["route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k|nt51917-standard-merge-gen-flash-alias@nt51927-standard-merge-256k|nt51927-standard-merge-256k-nt51917-standard-merge-gen-flash-alias|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k|nt51919-ab-merge-alias@nt51919-ab-merge-512k|nt51919-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1"] = "bank",
        ["route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k|nt51919-ab-merge-alias@nt51919-ab-merge-512k|nt51919-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input"] = "bank",
        ["route-7-nt51919-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51919-customized-merge.bin",
        ["route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k|nt51919-standard-merge-gen-flash-alias@nt51919-standard-merge-256k|nt51919-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51923-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51923-customized-merge.bin",
        ["route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k|nt51923-standard-merge-gen-flash@nt51923-standard-merge-256k|nt51923-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k|nt51925-standard-merge-gen-flash@nt51925-standard-merge-256k|nt51925-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k|nt51925-standard-merge-gen-flash@nt51925-standard-merge-fw2-256k|nt51925-standard-merge-fw2-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51926-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51926-customized-merge.bin",
        ["route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k|nt51926-standard-merge-gen-flash@nt51926-standard-merge-256k|nt51926-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51927-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51927-customized-merge.bin",
        ["route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k|nt51927-standard-merge-gen-flash@nt51927-standard-merge-256k|nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51928-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51928-customized-merge.bin",
        ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k|nt51928-standard-merge-gen-flash@nt51928-standard-merge-256k|nt51928-standard-merge-256k|standard-merge-for-nt51928-standard-merge-256k"] = "standard",
        ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k|nt51928-standard-merge-gen-flash@nt51928-standard-merge-512k|nt51928-standard-merge-512k|standard-merge-for-nt51928-standard-merge-512k"] = "standard",
        ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k|nt51928-standard-merge-gen-flash@nt51928-standard-merge-512k|nt51928-standard-merge-512k|standard-merge-for-nt51928-standard-merge-512k|with=ldc-input"] = "standard",
        ["route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k|nt51929-ab-merge@nt51929-ab-merge-512k|nt51929-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1"] = "bank",
        ["route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k|nt51929-ab-merge@nt51929-ab-merge-512k|nt51929-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input"] = "bank",
        ["route-7-nt51929-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51929-customized-merge.bin",
        ["route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k|nt51929-standard-merge-gen-flash@nt51929-standard-merge-256k|nt51929-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k|nt51932-ab-merge@nt51932-ab-merge-512k|nt51932-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1"] = "bank",
        ["route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k|nt51932-ab-merge@nt51932-ab-merge-512k|nt51932-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input"] = "bank",
        ["route-7-nt51932-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51932-customized-merge.bin",
        ["route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k|nt51932-standard-merge-gen-flash@nt51932-standard-merge-256k|nt51932-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "standard",
        ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks"] = "bank",
        ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks|without=dp-ab-input"] = "bank",
        ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k@format=desay|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks"] = "bank",
        ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks"] = "bank",
        ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks|without=dp-ab-input"] = "bank",
        ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k@format=desay|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks"] = "bank",
        ["route-7-nt51950-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51950-customized-merge.bin",
        ["route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-1024k|nt51950-standard-merge-1024k|standard-merge-for-nt51950-standard-merge-256k"] = "standard",
        ["route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-256k|nt51950-standard-merge-256k|standard-merge-for-nt51950-standard-merge-256k"] = "standard",
        ["route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-512k|nt51950-standard-merge-512k|standard-merge-for-nt51950-standard-merge-256k"] = "standard",
        ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks"] = "bank",
        ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|with=ldc-input"] = "bank",
        ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|without=dp-ab-input"] = "bank",
        ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|without=dp-ab-input|with=ldc-input"] = "bank",
        ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks"] = "bank",
        ["route-7-nt51951-16-customized-merge-14-not-applicable-7-generic|customized-merge|logical-output|customized-merge-for-logical-output"] = "nt51951-customized-merge.bin",
        ["route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k|nt51951-standard-merge-1024k|standard-merge-for-nt51951-with-ldc"] = "standard",
        ["route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k|nt51951-standard-merge-1024k|standard-merge-for-nt51951-with-ldc|with=ldc-input"] = "standard",
        ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k|nt51951-standard-merge-256k|standard-merge-for-nt51951-256k-with-ldc"] = "standard",
        ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k|nt51951-standard-merge-256k|standard-merge-for-nt51951-256k-with-ldc|with=ldc-input"] = "standard",
        ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc"] = "standard",
        ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc|with=ldc-input"] = "standard",
    };

    private static string[] NamingProjectionPins(string key, string[] original)
    {
        if (!NamingSelections.TryGetValue(key, out string? kind))
        {
            return original;
        }
        Assert.Contains("OutputNamingRequirement.TokenRequirements", original);
        string[] remaining = [.. original.Where(static path => path != "OutputNamingRequirement.TokenRequirements")];
        string[] added = kind switch
        {
            "standard" or "bank" => [],
            _ => ["OutputNamingRequirement.TokenRequirements[ic].SourceKind"],
        };
        return [.. remaining.Concat(added).Order(StringComparer.Ordinal)];
    }

    internal static bool MatchesExpectedDifferences(string key, ImmutableArray<PlanDifference> actual)
    {
        PlanDifference[] expected = [.. ExpectedNamingDifferences(key), .. ExpectedLdcDifferences(key)];
        // Exact paths AND expected/actual values: no extra difference can hide
        // behind the date decision or the unchanged General template.
        return expected.OrderBy(static difference => difference.Path, StringComparer.Ordinal).SequenceEqual(
            actual.OrderBy(static difference => difference.Path, StringComparer.Ordinal));
    }

    private static PlanDifference[] ExpectedNamingDifferences(string key)
    {
        return !NamingSelections.TryGetValue(key, out string? kind) || kind is "standard" or "bank"
            ? []
            : GeneralNamingDifferences(kind);
    }

    private static PlanDifference[] GeneralNamingDifferences(string productLiteral)
    {
        Dictionary<string, string?> tokenFacts = new(StringComparer.Ordinal)
        {
            ["TokenId"] = "ic",
            ["SourceKind"] = "compiled-ic",
            ["MetadataBindingId"] = null,
            ["MetadataSpaceId"] = null,
            ["MissingPolicy"] = "Block",
            ["Placeholder"] = null,
            ["Fact"] = "compiled-ic",
            ["FromFields"] = null,
            ["Formatter"] = "lowercase",
            ["DeclaredSourceKind"] = null,
        };
        return
        [
            new PlanDifference("OutputNamingRequirement.FileNameTemplate", productLiteral, "{ic}-customized-merge.bin"),
            new PlanDifference("OutputNamingRequirement.TokenOrder", "", "ic"),
            new PlanDifference("OutputNamingRequirement.TokenRequirements.Count", "0", "1"),
            .. tokenFacts.Select(static pair => new PlanDifference(
                "OutputNamingRequirement.TokenRequirements[ic]." + pair.Key, "<undeclared>", pair.Value)),
        ];
    }
}
