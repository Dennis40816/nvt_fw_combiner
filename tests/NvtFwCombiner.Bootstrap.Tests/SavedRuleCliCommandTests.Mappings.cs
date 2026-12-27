using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.Composition.SavedRuleIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Every 2.0 document, complete or not, gets the one retirement refusal and prints no rule.</summary>
    [Theory]
    [InlineData("validate", true)]
    [InlineData("mappings", true)]
    [InlineData("validate", false)]
    [InlineData("mappings", false)]
    public async Task SavedRuleV2DocumentIsRefusedAsRetired(string action, bool complete)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = complete ? ValidGeneralMergeV2RuleObject() : new JsonObject { ["schemaVersion"] = "2.0" };
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", action, rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"{V2Retired} at $.schemaVersion: {V2RetiredMessage}", result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
        Assert.Equal(rule, Assert.Single(Directory.EnumerateFiles(workspace.Root)));
    }

    private const string V2RetiredMessage =
        "Saved Rule 2.0 is retired. Rebuild the rule in Customized Merge and save it again.";
}
