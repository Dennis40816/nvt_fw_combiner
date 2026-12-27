using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Characterizes the source and target range text printed by Saved Rule inspection.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Mapping output preserves both single-byte ranges and the target address space.</summary>
    [Fact]
    public async Task SavedRuleMappingsPrintsExactSourceAndTargetRanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = JsonNode.Parse(ExampleV3)!.AsObject();
        json["output"] = new JsonObject { ["size"] = "0x4", ["fill"] = "0xA5" };
        json["copies"] = new JsonArray(new JsonObject
        {
            ["from"] = "source-bin",
            ["at"] = "0x0",
            ["to"] = "0x1",
            ["length"] = "0x1",
        });
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult mappings = await RunCliAsync(["saved-rule", "mappings", rule]);

        Assert.Equal(0, mappings.ExitCode);
        Assert.Empty(mappings.Error);
        Assert.EndsWith(
            string.Join(
                Environment.NewLine,
                "Mapping rows:",
                "  customized-merge-map-1: source-bin 0x0-0x0 (len 0x1) -> output-image 0x1-0x1 (len 0x1)",
                "CLI mapping fragments:",
                "  --mapping 0x0+0x1+0x1=<source-bin>",
                string.Empty),
            mappings.Output, StringComparison.Ordinal);
    }
}
