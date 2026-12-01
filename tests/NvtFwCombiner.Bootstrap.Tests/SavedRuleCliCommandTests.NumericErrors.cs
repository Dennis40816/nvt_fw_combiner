using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.Composition.SavedRuleIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Saved Rule numeric and binding boundary regressions.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>The shared Replace reader also refuses a decimal target offset without throwing.</summary>
    [Fact]
    public async Task GeneralReplaceRuleRejectsDecimalTargetOffsetWithTypedIssue()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = ReplaceCliCommandTests.ValidGeneralReplaceV2RuleObject();
        json["mappingFragments"]![0]!["targetOffset"] = JsonNode.Parse("1.0");
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(RangeOverflow, result.Error, StringComparison.Ordinal);
        Assert.Contains("targetOffset", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Every integer field rejects unsupported JSON numeric spellings with a typed issue.</summary>
    [Theory]
    [InlineData("imageInitialization", "capacity", V2ContractInvalid)]
    [InlineData("imageInitialization", "fillByte", V2ContractInvalid)]
    [InlineData("accessEnvelope", "maximumMappingCount", RangeOverflow)]
    [InlineData("accessEnvelope", "maximumTotalWriteBytes", RangeOverflow)]
    [InlineData("sourceRange", "start", IntegerNegative)]
    [InlineData("sourceRange", "length", RangeOverflow)]
    [InlineData("mappingFragment", "targetOffset", IntegerNegative)]
    public async Task GeneralMergeRuleRejectsDecimalIntegerFields(
        string section,
        string property,
        string expectedCode)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = ValidGeneralMergeV2RuleObject();
        JsonNode target = section switch
        {
            "sourceRange" => json["mappingFragments"]![0]!["sourceRange"]!,
            "mappingFragment" => json["mappingFragments"]![0]!,
            _ => json[section]!,
        };
        target[property] = JsonNode.Parse("1.0");
        string rule = await WriteRuleAsync(workspace, json);
        string source = workspace.Write("source.bin", [0x10]);

        CliRunResult result = await RunCliAsync([
            "general-merge", "preview", "--profile", "NT51950",
            "--rule", rule, "--slot", $"source-bin={source}",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains(expectedCode, result.Error, StringComparison.Ordinal);
    }

    /// <summary>Unknown slot bindings are usage errors and identify the offending id.</summary>
    [Fact]
    public async Task GeneralMergeRuleRejectsUnknownSlotBinding()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, ValidGeneralMergeV2RuleObject());
        string source = workspace.Write("source.bin", [0x10]);

        CliRunResult result = await RunCliAsync([
            "general-merge", "preview", "--profile", "NT51950",
            "--rule", rule, "--slot", $"source-bin={source}",
            "--slot", $"extra-source={source}",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("unknown --slot", result.Error, StringComparison.Ordinal);
        Assert.Contains("extra-source", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Source range end overflow is a typed refusal before any file inspection.</summary>
    [Fact]
    public async Task GeneralMergeRuleRejectsSourceRangeOverflowWithTypedIssue()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = ValidGeneralMergeV2RuleObject();
        json["mappingFragments"]![0]!["sourceRange"]!["start"] = long.MaxValue;
        string rule = await WriteRuleAsync(workspace, json);
        string source = workspace.Write("source.bin", [0x10]);

        CliRunResult result = await RunCliAsync([
            "general-merge", "preview", "--profile", "NT51950",
            "--rule", rule, "--slot", $"source-bin={source}",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains(RangeOverflow, result.Error, StringComparison.Ordinal);
        Assert.Contains("$.mappingFragments[0].sourceRange", result.Error, StringComparison.Ordinal);
    }
}
