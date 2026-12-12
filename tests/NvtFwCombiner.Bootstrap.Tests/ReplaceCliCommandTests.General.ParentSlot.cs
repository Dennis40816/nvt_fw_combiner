using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Rule slots cannot alias an exact Parent slot identifier.</summary>
    [Fact]
    public async Task Nt51926GeneralReplaceRejectsParentAndRuleSlotCollision()
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = ValidGeneralReplaceV2RuleObject();
        json["slotTemplates"]![0]!["slotTemplateId"] = "reference";
        json["mappingFragments"]![0]!["sourceSlot"]!["slotTemplateId"] =
            "reference";
        string rule = await WriteGeneralReplaceRuleAsync(workspace, json);

        SavedRuleV2InspectionResult inspection = SavedRuleV2Inspector.Inspect(rule);

        Assert.False(inspection.IsValid);
        Assert.Contains(
            inspection.Issues,
            issue => issue.Message.Contains("collides with exact Parent slot", StringComparison.Ordinal));
    }
}
