// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Pins the complete independent IC parent identity copied into General Merge rules.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>A silent change to any copied parent identity field fails independently of CLI round trips.</summary>
    [Theory]
    [InlineData("NT51950", "ic-files-nt51950", "nt51950-general-merge-logical-candidate")]
    [InlineData("NT51951", "ic-files-nt51951", "nt51951-general-merge-logical-candidate")]
    public void GeneralMergeParentIdentityMatchesIndependentDeclarationPins(string icId, string bundleId, string profileId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(bundleId);
        ArgumentNullException.ThrowIfNull(profileId);
        // YAML route profiles and logical-family-id supply the names and profile
        // version. The locked source union H3 pins all three content hashes.
        const string treeDigest = "f87d455b5ca9c1c3cbd5d442713d57f6035988ddb8a2c5219300dfcb75f382e0";
        SavedRuleParentIdentity expected = new(bundleId, "1.0.0", treeDigest, profileId, "0.1.0", treeDigest,
            "nt51950-nt51951-dp-perspective", "1.0.0", treeDigest, "logical-output");

        JsonObject rule = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject(), icId: icId);
        SavedRuleParentIdentity actual = Assert.IsType<SavedRuleParentIdentity>(
            rule["parentBinding"]!.Deserialize<SavedRuleParentIdentity>(JsonSerializerOptions.Web));

        Assert.Equal(expected, actual);
    }
}
