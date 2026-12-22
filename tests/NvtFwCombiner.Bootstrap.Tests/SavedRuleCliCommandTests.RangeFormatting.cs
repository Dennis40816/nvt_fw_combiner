using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Characterizes the source and target range text printed by Saved Rule inspection.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>
    /// Mapping output preserves both single-byte ranges and the target address space, and
    /// validate and mappings print the same identity for one document.
    /// </summary>
    [Fact]
    public async Task SavedRuleMappingsV2PrintsExactSourceAndTargetRanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        string rule = await WriteRuleAsync(workspace, json);
        string identity = ExpectedInspectionHeader(json);

        CliRunResult validate = await RunCliAsync(["saved-rule", "validate", rule]);
        CliRunResult mappings = await RunCliAsync(["saved-rule", "mappings", rule]);

        Assert.Equal(0, validate.ExitCode);
        Assert.Empty(validate.Error);
        Assert.Equal(identity, validate.Output);
        Assert.Equal(0, mappings.ExitCode);
        Assert.Empty(mappings.Error);
        Assert.Equal(
            identity + JoinLines(
                "Mapping rows:",
                "  reviewed-copy-operation: source-bin 0x0-0x0 (len 0x1) -> output-image 0x1-0x1 (len 0x1)",
                "CLI mapping fragments:",
                "  --mapping 0x0+0x1+0x1=<source-bin>"),
            mappings.Output);
    }

    private static string ExpectedInspectionHeader(JsonObject json)
    {
        JsonNode parent = json["parentBinding"]!;
        string hash = SavedCompositionRuleV2ContentHasher.Calculate(
            JsonSerializer.SerializeToElement(json));
        return JoinLines(
            "Rule: copy-display-window 1.0.0",
            $"Content SHA256: {hash}",
            "Lifecycle: Draft",
            "Trusted: False",
            $"Parent: {ParentText(parent, "bundleId")} / {ParentText(parent, "profileId")} / {ParentText(parent, "familyId")} / {ParentText(parent, "mapId")}",
            "Mappings: 1");
    }

    private static string ParentText(JsonNode parent, string propertyName)
    {
        return parent[propertyName]!.GetValue<string>();
    }

    private static string JoinLines(params string[] lines)
    {
        return string.Concat(lines.Select(static line => line + Environment.NewLine));
    }
}
