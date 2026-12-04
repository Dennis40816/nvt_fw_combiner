using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Bootstrap.Tests.BootstrapTestData;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Rule slots cannot alias an exact Parent slot identifier.</summary>
    [Fact]
    public async Task Nt51926GeneralReplaceRejectsParentAndRuleSlotCollision()
    {
        using var workspace = TempWorkspace.Create();
        string reference = workspace.Write(
            "reference.bin",
            CreatePattern(0x40000, 0x56));
        JsonObject json = ValidGeneralReplaceV2RuleObject();
        json["slotTemplates"]![0]!["slotTemplateId"] = "reference";
        json["mappingFragments"]![0]!["sourceSlot"]!["slotTemplateId"] =
            "reference";
        string rule = await WriteGeneralReplaceRuleAsync(workspace, json);

        SavedRuleV2DraftLoadResult<GeneralMappingDraftState> load =
            LoadGeneralReplaceRule(rule, reference, sourcePath: null);

        Assert.False(load.IsValid);
        Assert.Contains(
            load.Issues,
            issue => issue.Message.Contains("collides with exact Parent slot", StringComparison.Ordinal));
    }
}
