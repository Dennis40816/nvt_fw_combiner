// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Pins the complete independent IC parent identity copied into Customized Merge rules.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>A silent change to any copied parent identity field fails independently of CLI round trips.</summary>
    [Theory]
    [InlineData("NT51950", "ic-files-nt51950", "nt51950-customized-merge-logical-candidate")]
    [InlineData("NT51951", "ic-files-nt51951", "nt51951-customized-merge-logical-candidate")]
    public void GeneralMergeParentIdentityMatchesIndependentDeclarationPins(string icId, string bundleId, string profileId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(bundleId);
        ArgumentNullException.ThrowIfNull(profileId);
        // YAML route profiles and logical-family-id supply the names and profile
        // version. The locked source union H3 pins all three content hashes,
        // including both ADR 0076 end-flag and ADR 0089 overlay declarations.
        // 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
        // 2026-12-12: the source union includes catalog/customizations.yaml.
        // 2026-12-13 item 44 (ADR 0099): the General Replace declarations leave the source union.
        // 2026-12-14: merged with 1.3.0 #902 (INX vendor options). Measured on the merged tree.
        // Item 46 renames the logical rules, bindings and route IDs.
        // 2026-12-18: the NT51928BT Standard Merge files join the source union.
        // 2026-12-22: NT51951 AB/Standard LDC declarations rebind the merged source union.
        const string treeDigest = "97f95cb3dee605f2eb5f8425b3e25722fdfb21c51b0b8f3595c19b31d345809d";
        SavedRuleParentIdentity expected = new(bundleId, "1.0.0", treeDigest, profileId, "0.1.0", treeDigest,
            "nt51950-nt51951-dp-perspective", "1.0.0", treeDigest, "logical-output");

        JsonObject rule = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject(), icId: icId);
        SavedRuleParentIdentity actual = Assert.IsType<SavedRuleParentIdentity>(
            rule["parentBinding"].Deserialize<SavedRuleParentIdentity>(JsonSerializerOptions.Web));

        Assert.Equal(expected, actual);
    }
}
