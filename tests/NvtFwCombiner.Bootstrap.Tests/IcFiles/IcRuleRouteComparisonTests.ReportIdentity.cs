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
        string familyHash = IcMetadataEnvelopeProductTests.FormatFamilyHash(products.Catalog);
        Assert.Equal(familyHash, actual[nameof(AbMergeFormatRunSummary.FamilyContentHash)]!.GetValue<string>());
        JsonObject normalized = expected.DeepClone().AsObject();
        normalized[nameof(AbMergeFormatRunSummary.FamilyContentHash)] = familyHash;
        return normalized;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>The AB comparison admits only the embedded family identity and preserves all other fields.</summary>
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
            actual[nameof(AbMergeFormatRunSummary.FamilyContentHash)] = IcMetadataEnvelopeProductTests.FormatFamilyHash(Comparison.Products.Catalog);
            DeliveredReportComparison.AssertEqual(Comparison.ExpectedAbFormatSummary(expected, actual), actual, "AbMergeFormat");
            Assert.Equal("v2-family-identity", expected[nameof(AbMergeFormatRunSummary.FamilyContentHash)]!.GetValue<string>());
            actual[field] = "changed";

            _ = Assert.ThrowsAny<XunitException>(() =>
                DeliveredReportComparison.AssertEqual(Comparison.ExpectedAbFormatSummary(expected, actual), actual, "AbMergeFormat"));
        }

        /// <summary>The whole IC tree digest cannot stand in for the embedded family document hash.</summary>
        [Fact]
        public void AbReportIdentityComparisonRejectsTreeDigest()
        {
            JsonObject expected = new()
            {
                [nameof(AbMergeFormatRunSummary.FamilyContentHash)] = "v2-family-identity",
                [nameof(AbMergeFormatRunSummary.FormatId)] = "common",
            };
            JsonObject actual = expected.DeepClone().AsObject();
            actual[nameof(AbMergeFormatRunSummary.FamilyContentHash)] = Comparison.Products.DynamicSource.Capture.Capture!.Identity.TreeDigest;

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.ExpectedAbFormatSummary(expected, actual));
        }
    }
}
