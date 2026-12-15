using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.Composition.SavedRuleIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Inspection requires saving the same mappings against the current IC tree.</summary>
    [Theory]
    [InlineData("validate")]
    [InlineData("mappings")]
    public async Task GeneralMergeSavedRuleWithPreviousTreeParentRequiresResave(string action)
    {
        const string previousTree = "c060132ada584a1680ea5a504ea1834bffe25b4e341789ac2ffad862ba4c4247";
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        JsonObject parent = rule["parentBinding"]!.AsObject();
        parent["bundleContentHash"] = previousTree;
        parent["profileContentHash"] = previousTree;
        parent["familyContentHash"] = previousTree;
        string previous = await WriteRuleAsync(workspace, rule);

        CliRunResult rejected = await RunCliAsync(["saved-rule", action, previous]);

        Assert.Equal(1, rejected.ExitCode);
        Assert.Contains($"{V2ParentNarrowingInvalid} at $.parentBinding:", rejected.Error, StringComparison.Ordinal);
        string current = await WriteRuleAsync(workspace, WithCurrentGeneralMergeParent(rule), "current.json");
        CliRunResult inspected = await RunCliAsync(["saved-rule", action, current]);

        Assert.Equal(0, inspected.ExitCode);
        Assert.Empty(inspected.Error);
    }
}
