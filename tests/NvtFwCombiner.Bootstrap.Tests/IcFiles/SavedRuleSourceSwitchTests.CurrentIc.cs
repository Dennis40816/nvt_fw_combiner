// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Covers current IC Saved Rule persistence independently of retained V2 compilation.</summary>
public sealed partial class SavedRuleSourceSwitchTests
{
    /// <summary>Current IC identity survives a real save while retained V2 compilation cannot resolve or plan on IC.</summary>
    [Fact]
    public async Task CurrentIcSavedMergeReloadsUnchangedAndRefusesRetainedV2Compilation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(fillByte: 0), fixture.IcSource);
        (string path, SavedRuleExecutionIdentity identity) = await SaveRuleAsync(fixture.Production, workspace, rule);
        string source = workspace.Write("source.bin", [0x31]);
        Dictionary<string, string> slots = new(StringComparer.Ordinal) { ["source-bin"] = source };

        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = fixture.Ic.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
            "NT51950", path, slots);
        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> installed = fixture.Production.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
            "NT51950", path, slots);
        SavedRuleV2InspectionResult inspected = fixture.Production.SavedRuleAuthoring.InspectSavedRuleV2(path);

        Assert.True(loaded.IsValid, Describe(loaded.Issues));
        Assert.True(installed.IsValid, Describe(installed.Issues));
        Assert.True(inspected.IsValid, Describe(inspected.Issues));
        Assert.Equal(identity, loaded.ExecutionIdentity);
        Assert.Equal(identity, installed.ExecutionIdentity);
        Assert.Equal(identity, inspected.Identity);
        Assert.Equal(identity.Parent, loaded.ParentBinding);
        Assert.Equal(identity.Parent, installed.ParentBinding);
        Assert.Equal(Assert.IsType<IcBuiltInFirmwareSource>(fixture.IcSource)
            .ReadGeneralMergeParent("NT51950").Require().ParentBinding, identity.Parent);

        string retainedPath = await SavedRuleCliCommandTests.WriteRuleAsync(workspace,
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(fillByte: 0), "retained-v2.json");
        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> previous = fixture.V2.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
            "NT51950", retainedPath, slots);
        Assert.True(previous.IsValid, Describe(previous.Issues));
        GeneralAuthoringSessionPreparation preparation = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            new CanonicalTestContext(fixture.V2), "NT51950", previous.Draft!,
            SavedRuleV121ParentBindingCompatibilityTests.TrustedPublishedPolicy(previous), TestContext.Current.CancellationToken);
        Assert.True(preparation.Succeeded, string.Join(";", preparation.Issues));
        ActiveSessionSnapshot oldSession = Assert.IsType<ActiveSessionSnapshot>(preparation.AcceptedSession);
        GeneralMergeDraftState currentDraft = Assert.IsType<GeneralMergeDraftState>(loaded.Draft);
        GeneralMergeDraftState retainedDraft = new(currentDraft.OutputInitializer,
            currentDraft.Mappings.WithSavedRuleResourcePolicy(SavedRuleV121ParentBindingCompatibilityTests.TrustedPublishedPolicy(loaded)));

        await AssertRetainedV2CompilationRefusedAsync(oldSession, retainedDraft);
    }
}
