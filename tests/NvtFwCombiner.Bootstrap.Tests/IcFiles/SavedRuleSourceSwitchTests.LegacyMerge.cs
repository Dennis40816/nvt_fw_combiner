// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class SavedRuleSourceSwitchTests
{
    /// <summary>A literal v1.2.1 Customized Merge parent is refused while loading, before CLI execution.</summary>
    [Fact]
    public async Task V121CustomizedMergeRuleIsRefusedDuringLoadBeforeCliExecution()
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
        string source = workspace.Write("source.bin", [0x10]);

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = fixture.Production.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
            "NT51926", path, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = source });
        CliRunResult cli = await CliTestHarness.RunAsync(fixture.Production, ExperienceIds.GeneralMerge,
            ["preview", "--profile", "NT51926", "--rule", path, "--slot", $"source-bin={source}"],
            TestContext.Current.CancellationToken);

        Assert.False(loaded.IsValid);
        Assert.Null(loaded.Draft);
        Assert.Contains(loaded.Issues, static issue => issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid);
        Assert.NotEqual(0, cli.ExitCode);
        Assert.Contains(SavedRuleIssueCodes.V2ParentNarrowingInvalid, cli.Error, StringComparison.Ordinal);
    }
}
