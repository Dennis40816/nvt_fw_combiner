// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises IC parent admission through the source-selected Saved Rule adapter.</summary>
public sealed class IcSavedRuleParentAdmissionTests(BuiltInFirmwareSourceFixture fixture)
    : IClassFixture<BuiltInFirmwareSourceFixture>
{
    /// <summary>An unpublished member retains the complete V2 parent refusal before reading a rule file.</summary>
    [Fact]
    public void UnpublishedGeneralMergeParentRetainsV2Refusal()
    {
        BuiltInSavedRuleAuthoring v2 = new(fixture.V2);
        BuiltInSavedRuleAuthoring ic = new(fixture.Ic);

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> expected = v2.LoadGeneralMergeSavedRule(
            "NT51925", "missing.json", new Dictionary<string, string>(StringComparer.Ordinal));
        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> actual = ic.LoadGeneralMergeSavedRule(
            "NT51925", "missing.json", new Dictionary<string, string>(StringComparer.Ordinal));

        Assert.False(expected.IsValid);
        Assert.False(actual.IsValid);
        Assert.Equal(SavedRuleIssueCodes.ParentUnavailable, Assert.Single(expected.Issues).Code);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "load"));
    }

    /// <summary>A rule saved with the current IC parent is admitted by load and inspection.</summary>
    [Fact]
    public async Task CurrentIcParentIsAdmittedAfterSaving()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(), fixture.Ic);
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule);
        BuiltInSavedRuleAuthoring authoring = new(fixture.Ic);
        SavedRuleParentIdentity expected = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic)
            .ReadGeneralMergeSavedRuleParents().Require()["NT51950"].ParentBinding;

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = authoring.LoadGeneralMergeSavedRule(
            "NT51950", path, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = "source.bin" });
        SavedRuleV2InspectionResult inspected = authoring.InspectSavedRuleV2(path);

        Assert.True(loaded.IsValid, string.Join(";", loaded.Issues));
        Assert.True(inspected.IsValid, string.Join(";", inspected.Issues));
        Assert.Equal(expected, loaded.ParentBinding);
        Assert.Equal(expected, inspected.Identity!.Parent);
        Assert.Equal(loaded.ExecutionIdentity, inspected.Identity);
    }

    /// <summary>Earlier preview parents are refused without conversion.</summary>
    [Fact]
    public async Task V2ParentIsRefusedWithExplicitParentCode()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace,
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject());
        BuiltInSavedRuleAuthoring authoring = new(fixture.Ic);

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = authoring.LoadGeneralMergeSavedRule(
            "NT51950", path, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = "source.bin" });
        SavedRuleV2InspectionResult inspected = authoring.InspectSavedRuleV2(path);

        Assert.False(loaded.IsValid);
        Assert.Null(loaded.Draft);
        Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, Assert.Single(loaded.Issues).Code);
        Assert.False(inspected.IsValid);
        Assert.Null(inspected.Identity);
        Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, Assert.Single(inspected.Issues).Code);
    }

    /// <summary>Every parent component participates in exact admission.</summary>
    [Theory]
    [InlineData("bundleId")]
    [InlineData("bundleVersion")]
    [InlineData("bundleContentHash")]
    [InlineData("profileId")]
    [InlineData("profileVersion")]
    [InlineData("profileContentHash")]
    [InlineData("familyId")]
    [InlineData("familyVersion")]
    [InlineData("familyContentHash")]
    [InlineData("mapId")]
    public async Task AlteredParentIsRefused(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(), fixture.Ic);
        JsonObject parent = Assert.IsType<JsonObject>(rule["parentBinding"]);
        parent[field] = field.EndsWith("Hash", StringComparison.Ordinal)
            ? new string('0', 64) : parent[field]!.GetValue<string>() + "-foreign";
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule);
        BuiltInSavedRuleAuthoring authoring = new(fixture.Ic);

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = authoring.LoadGeneralMergeSavedRule(
            "NT51950", path, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = "source.bin" });

        Assert.False(loaded.IsValid);
        Assert.Null(loaded.ExecutionIdentity);
        Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, Assert.Single(loaded.Issues).Code);
    }

    /// <summary>A current parent from another IC cannot authorize this IC's rule.</summary>
    [Fact]
    public async Task ForeignIcParentIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace,
            SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
                SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(), fixture.Ic, "NT51951"));
        BuiltInSavedRuleAuthoring authoring = new(fixture.Ic);

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = authoring.LoadGeneralMergeSavedRule(
            "NT51950", path, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = "source.bin" });

        Assert.False(loaded.IsValid);
        Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, Assert.Single(loaded.Issues).Code);
    }
}
