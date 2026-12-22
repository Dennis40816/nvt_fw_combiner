// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge Saved Rule refusal regressions.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Unreadable initializer numbers and overflowing ranges produce typed validation refusals.</summary>
    [Theory]
    [InlineData("imageInitialization", "capacity", "4.0", "saved-rule.range.overflow")]
    [InlineData("imageInitialization", "fillByte", "165.0", "saved-rule.range.overflow")]
    [InlineData("imageInitialization", "capacity", "9223372036854775807", "saved-rule.v2.contract-invalid")]
    [InlineData("sourceRange", "start", "9223372036854775807", "saved-rule.range.overflow")]
    [InlineData("sourceRange", "length", "9223372036854775808", "saved-rule.range.overflow")]
    [InlineData("mapping", "targetOffset", "9223372036854775807", "saved-rule.range.overflow")]
    [InlineData("sourceRange", "start", "0.0", "saved-rule.integer.negative")]
    [InlineData("sourceRange", "length", "1.0", "saved-rule.range.overflow")]
    [InlineData("mapping", "targetOffset", "1.0", "saved-rule.integer.negative")]
    [InlineData("accessEnvelope", "maximumMappingCount", "1.0", "saved-rule.range.overflow")]
    [InlineData("accessEnvelope", "maximumTotalWriteBytes", "1.0", "saved-rule.range.overflow")]
    public async Task SavedRuleValidateReportsTypedGeneralMergeNumericFailures(
        string parent,
        string property,
        string number,
        string expectedCode)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(expectedCode);
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        JsonNode container = parent switch
        {
            "sourceRange" => json["mappingFragments"]![0]!["sourceRange"]!,
            "mapping" => json["mappingFragments"]![0]!,
            _ => json[parent]!,
        };
        container[property] = JsonNode.Parse(number);
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(expectedCode, result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
    }
}
