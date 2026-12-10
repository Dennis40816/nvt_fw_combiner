// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.Composition.SavedRuleIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Saved rules cannot restore retired AB profile identities.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>A saved rule naming a retired profile fails at typed parent admission.</summary>
    [Theory]
    [InlineData("nt51950-ab-merge-desay")]
    [InlineData("nt51951-ab-merge-desay")]
    public async Task SavedRuleCannotRestoreRetiredDesayProfileAsync(string profileId)
    {
        using TempWorkspace workspace = TempWorkspace.Create("saved-rule-retired-profile");
        JsonObject json = ValidGeneralMergeV2RuleObject();
        json["parentBinding"]!["profileId"] = profileId;
        string rule = await WriteRuleAsync(workspace, json);
        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(V2ParentNarrowingInvalid, result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Mappings:", result.Output, StringComparison.Ordinal);
    }
}
