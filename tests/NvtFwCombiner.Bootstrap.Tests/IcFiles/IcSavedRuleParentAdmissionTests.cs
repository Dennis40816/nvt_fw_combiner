// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises IC parent admission through the source-selected Saved Rule adapter.</summary>
public sealed class IcSavedRuleParentAdmissionTests(BuiltInFirmwareSourceFixture fixture)
    : IClassFixture<BuiltInFirmwareSourceFixture>
{
    /// <summary>A rule saved with the current IC parent is admitted by inspection.</summary>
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

        SavedRuleV2InspectionResult inspected = authoring.InspectSavedRuleV2(path);

        Assert.True(inspected.IsValid, string.Join(";", inspected.Issues));
        Assert.Equal(expected, inspected.Identity!.Parent);
    }

    /// <summary>The v2 loader defaults an omitted fill byte to zero and preserves an explicit byte.</summary>
    [Theory]
    [InlineData(true, (byte)0x00)]
    [InlineData(false, (byte)0xA5)]
    public async Task GeneralMergeDraftPreservesFillByte(bool omitFill, byte expected)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(fillByte: 0xA5), fixture.Ic);
        if (omitFill)
        {
            Assert.True(rule["imageInitialization"]!.AsObject().Remove("fillByte"));
        }

        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule);
        SavedRuleV2GeneralMergeAdmissionContext context = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic)
            .ReadGeneralMergeSavedRuleParents().Require()["NT51950"];
        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = SavedRuleV2GeneralMergeDraftLoader.Load(
            path, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = "source.bin" }, context);

        Assert.True(loaded.IsValid, string.Join(";", loaded.Issues));
        Assert.Equal(expected, loaded.Draft!.OutputInitializer.FillByte);
    }

    /// <summary>Earlier preview parents are refused without conversion.</summary>
    [Fact]
    public async Task V2ParentIsRefusedWithExplicitParentCode()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace,
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject());
        BuiltInSavedRuleAuthoring authoring = new(fixture.Ic);

        SavedRuleV2InspectionResult inspected = authoring.InspectSavedRuleV2(path);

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

        SavedRuleV2InspectionResult inspected = authoring.InspectSavedRuleV2(path);

        Assert.False(inspected.IsValid);
        Assert.Null(inspected.Identity);
        Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, Assert.Single(inspected.Issues).Code);
    }
}
