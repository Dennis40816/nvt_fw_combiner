// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Owns the single approved AB report family identity substitution.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private JsonObject ExpectedAbFormatSummary(JsonObject expected, JsonObject actual)
    {
        string treeDigest = products.DynamicSource.Capture.Capture!.Identity.TreeDigest;
        Assert.Equal(treeDigest, actual[nameof(AbMergeFormatRunSummary.FamilyContentHash)]!.GetValue<string>());
        JsonObject normalized = expected.DeepClone().AsObject();
        normalized[nameof(AbMergeFormatRunSummary.FamilyContentHash)] = treeDigest;
        return normalized;
    }

    /// <summary>The AB comparison admits only the captured tree identity and preserves all other fields.</summary>
    [Theory]
    [InlineData(nameof(AbMergeFormatRunSummary.FamilyContentHash))]
    [InlineData(nameof(AbMergeFormatRunSummary.FormatId))]
    public void AbReportIdentityComparisonRejectsOtherChanges(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        JsonObject expected = new()
        {
            [nameof(AbMergeFormatRunSummary.FamilyContentHash)] = "v2-family-identity",
            [nameof(AbMergeFormatRunSummary.FormatId)] = "common",
        };
        JsonObject actual = expected.DeepClone().AsObject();
        actual[nameof(AbMergeFormatRunSummary.FamilyContentHash)] = products.DynamicSource.Capture.Capture!.Identity.TreeDigest;
        DeliveredReportComparison.AssertEqual(ExpectedAbFormatSummary(expected, actual), actual, "AbMergeFormat");
        Assert.Equal("v2-family-identity", expected[nameof(AbMergeFormatRunSummary.FamilyContentHash)]!.GetValue<string>());
        actual[field] = "changed";

        _ = Assert.ThrowsAny<XunitException>(() =>
            DeliveredReportComparison.AssertEqual(ExpectedAbFormatSummary(expected, actual), actual, "AbMergeFormat"));
    }
}
