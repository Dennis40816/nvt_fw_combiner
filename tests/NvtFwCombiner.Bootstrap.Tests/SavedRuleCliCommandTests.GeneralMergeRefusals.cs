// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge Saved Rule refusal regressions.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Every supplied binding must belong to the rule or its exact trusted Parent.</summary>
    [Theory]
    [InlineData("preview")]
    [InlineData("build")]
    public async Task GeneralMergeRejectsUnknownSuppliedSlotBeforeExecution(string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string rule = await WriteRuleAsync(workspace, WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject()));
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");
        string[] outputOptions = action == "build" ? ["--output", output] : [];
        Dictionary<string, string> bindings = new(StringComparer.Ordinal)
        {
            ["source-bin"] = source,
            ["source-bni"] = source,
        };

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded =
            BootstrapTestHost.Services.SavedRuleAuthoring.LoadGeneralMergeSavedRule("NT51950", rule, bindings);
        CliRunResult result = await RunCliAsync([
            "general-merge", action, "--profile", "51950", "--rule", rule,
            "--slot", $"source-bin={source}", "--slot", $"source-bni={source}", "--report", report,
            .. outputOptions,
        ]);

        Assert.False(loaded.IsValid);
        Assert.Null(loaded.Draft);
        Assert.Contains(loaded.Issues, issue => issue.Code == "saved-rule.mapping-row.source-reference");
        Assert.Equal(64, result.ExitCode);
        Assert.Contains("source-bni", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("saved-rule.lifecycle", result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
        Assert.False(File.Exists(output));
        Assert.False(File.Exists(report));
    }

    /// <summary>Unreadable initializer numbers and overflowing ranges produce typed refusals without output.</summary>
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
    public async Task GeneralMergeSavedRuleNumericFailuresAreTypedAndWriteNothing(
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
        string source = workspace.Write("source.bin", [0x10]);
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "51950", "--rule", rule,
            "--slot", $"source-bin={source}", "--output", output, "--report", report,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains(expectedCode, result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
        Assert.False(File.Exists(output));
        Assert.False(File.Exists(report));
    }
}
