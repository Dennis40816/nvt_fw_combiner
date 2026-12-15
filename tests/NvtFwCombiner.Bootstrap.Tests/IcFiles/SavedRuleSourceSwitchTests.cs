// Copyright (c) 2026. All rights reserved.

using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises Saved Rule compatibility across the real source switch without weakening parent matching.</summary>
public sealed partial class SavedRuleSourceSwitchTests(SavedRuleSourceSwitchFixture fixture) : IClassFixture<SavedRuleSourceSwitchFixture>
{
    /// <summary>An altered parent remains refused by the same exact matcher after the source switch.</summary>
    [Fact]
    public async Task IcHostStillRejectsAnUndeclaredParentHash()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject());
        JsonObject parent = Assert.IsType<JsonObject>(rule["parentBinding"]);
        parent["bundleContentHash"] = new string('0', 64);
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule);

        SavedRuleV2InspectionResult inspected = fixture.Ic.SavedRuleAuthoring.InspectSavedRuleV2(path);

        Assert.False(inspected.IsValid);
        Assert.Contains(inspected.Issues, static issue => issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid);
        Assert.Null(inspected.Identity);
    }

    private static async Task<(string Path, SavedRuleExecutionIdentity Identity)> SaveRuleAsync(
        CompositionHostServices host, TempWorkspace workspace, JsonObject rule)
    {
        string opened = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule, "opened.json");
        SavedRuleV2InspectionResult inspection = host.SavedRuleAuthoring.InspectSavedRuleV2(opened);
        Assert.True(inspection.IsValid, Describe(inspection.Issues));
        SavedRuleExecutionIdentity identity = Assert.IsType<SavedRuleExecutionIdentity>(inspection.Identity);
        string saved = workspace.Write("saved.json", Encoding.UTF8.GetBytes(rule.ToJsonString()));
        return (saved, identity);
    }

    private static CapabilityRouteIdentity MergeIdentity()
    {
        return new CapabilityRouteIdentity("NT51950", ExperienceIds.GeneralMerge, "not-applicable", "generic");
    }

    private static string Describe(IReadOnlyList<SavedRuleValidationIssue> issues)
    {
        return string.Join(";", issues.Select(static issue => issue.Code + ": " + issue.Message));
    }
}
