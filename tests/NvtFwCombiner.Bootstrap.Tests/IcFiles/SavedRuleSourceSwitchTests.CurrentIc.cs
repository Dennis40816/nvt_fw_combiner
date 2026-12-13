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
        SavedRuleV2InspectionResult inspected = fixture.Production.SavedRuleAuthoring.InspectSavedRuleV2(path);

        Assert.True(inspected.IsValid, Describe(inspected.Issues));
        Assert.Equal(identity, inspected.Identity);
        Assert.Equal(Assert.IsType<IcBuiltInFirmwareSource>(fixture.IcSource)
            .ReadGeneralMergeParent("NT51950").Require().ParentBinding, identity.Parent);

        string source = workspace.Write("source.bin", [0x31]);
        GeneralMergeDraftState retainedDraft = GeneralTestDraftFactory.CreateMergeDraft("4",
            [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("source-bin", source, "0", "1", "1")]);
        GeneralAuthoringSessionPreparation preparation = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            new CanonicalTestContext(fixture.V2), "NT51950", retainedDraft, TestContext.Current.CancellationToken);
        Assert.True(preparation.Succeeded, string.Join(";", preparation.Issues));
        ActiveSessionSnapshot oldSession = Assert.IsType<ActiveSessionSnapshot>(preparation.AcceptedSession);

        await AssertRetainedV2CompilationRefusedAsync(oldSession, retainedDraft, fixture.Production);
    }
}
