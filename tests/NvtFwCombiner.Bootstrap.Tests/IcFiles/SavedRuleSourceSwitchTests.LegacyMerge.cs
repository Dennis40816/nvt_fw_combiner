// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class SavedRuleSourceSwitchTests
{
    /// <summary>Both inspection commands refuse the literal 1.2.1 Customized Merge parent.</summary>
    [Theory]
    [InlineData("validate")]
    [InlineData("mappings")]
    public async Task V121CustomizedMergeParentIsRefused(string action)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject();
        // Literal v1.2.1 parent retained in the pre-switch compatibility test at 3df96a4b7a16.
        rule["parentBinding"] = JsonNode.Parse("""
            {
              "bundleId": "nt51923-nt51926-general-merge-logical-candidate",
              "bundleVersion": "1.1.13-tp-svn.1",
              "bundleContentHash": "d9769ec15efe2f5ed47a8414bae9cdf167769187e4ee108fe0c4653484ea6f64",
              "profileId": "nt51926-general-merge-logical-candidate",
              "profileVersion": "0.1.0",
              "profileContentHash": "8b1c8bbcfeb4390d0431913d7d858cebb14620eb4688a20b7bf92e18ce14aa40",
              "familyId": "nt51923-nt51926",
              "familyVersion": "1.2.1",
              "familyContentHash": "50e9918cea0d414af4aeb15e06bc441f7a060342a5a9493521a2f24b0676a738",
              "mapId": "logical-output"
            }
            """);
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule);

        SavedRuleV2InspectionResult inspected = fixture.Production.SavedRuleAuthoring.InspectSavedRuleV2(path);
        CliRunResult cli = await CliTestHarness.RunAsync(
            ["saved-rule", action, path], TestContext.Current.CancellationToken);

        Assert.False(inspected.IsValid);
        Assert.Null(inspected.Identity);
        Assert.Contains(inspected.Issues, static issue => issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid);
        Assert.Equal(1, cli.ExitCode);
        Assert.Empty(cli.Output);
        Assert.Contains(SavedRuleIssueCodes.V2ParentNarrowingInvalid, cli.Error, StringComparison.Ordinal);
    }
}
