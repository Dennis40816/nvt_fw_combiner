// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates omitted-fill execution parity from exact saved-parent compatibility.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Each admitted source parent compiles, previews and builds the complete V2 explicit-zero result.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AdmittedSavedRuleOmittedFillMatchesV2ExplicitZero(bool useIc)
        {
            using TempWorkspace workspace = TempWorkspace.Create("saved-rule-omitted-fill");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(useIc);
            string source = workspace.Write("source.bin", [0x10]);
            JsonObject explicitZero = SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(capacity: 3, fillByte: 0);
            JsonObject omitted = explicitZero.DeepClone().AsObject();
            Assert.True(omitted["imageInitialization"]!.AsObject().Remove("fillByte"));
            // This is an execution control with each source's admitted parent, not old-document compatibility.
            JsonObject admitted = useIc
                ? SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(omitted, Comparison.Products.DynamicSource)
                : omitted;
            string zeroPath = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, explicitZero, "zero.json");
            string omittedPath = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, admitted, "omitted.json");

            (CompiledComposition expected, CompositionRunResult expectedPreview, CompositionRunResult expectedBuild) =
                await RunOmittedFillSavedRuleAsync(v2, zeroPath, source, workspace.PathFor("v2/result.bin"));
            (CompiledComposition actual, CompositionRunResult actualPreview, CompositionRunResult actualBuild) =
                await RunOmittedFillSavedRuleAsync(current, omittedPath, source, workspace.PathFor("current/result.bin"));

            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            AssertSavedRuleFillRunEqual(expectedPreview, actualPreview);
            AssertSavedRuleFillRunEqual(expectedBuild, actualBuild);
            Assert.Equal(expectedBuild.OutputBytes.ToArray(), actualPreview.OutputBytes.ToArray());
            Assert.Equal(3, actualBuild.OutputBytes.Length);
        }

        /// <summary>The same omitted-fill V2 document executes on V2 and remains explicitly refused at IC parent admission.</summary>
        [Fact]
        public async Task SavedRuleOmittedFillSameV2DocumentHasSeparateIcParentRefusal()
        {
            using TempWorkspace workspace = TempWorkspace.Create("saved-rule-old-parent-fill");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices ic = await Comparison.CtrlRamHostAsync(true);
            string source = workspace.Write("source.bin", [0x10]);
            JsonObject rule = SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(capacity: 3, fillByte: 0);
            string explicitZeroPath = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule, "zero.json");
            Assert.True(rule["imageInitialization"]!.AsObject().Remove("fillByte"));
            string samePath = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule, "same-rule.json");
            Dictionary<string, string> slots = new(StringComparer.Ordinal) { ["source-bin"] = source };

            SavedRuleV2DraftLoadResult<GeneralMergeDraftState> previous = v2.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
                "NT51950", samePath, slots);
            SavedRuleV2DraftLoadResult<GeneralMergeDraftState> current = ic.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
                "NT51950", samePath, slots);
            SavedRuleV2DraftLoadResult<GeneralMergeDraftState> explicitRefusal = ic.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
                "NT51950", explicitZeroPath, slots);
            (CompiledComposition _, CompositionRunResult preview, CompositionRunResult build) =
                await RunOmittedFillSavedRuleAsync(v2, samePath, source, workspace.PathFor("v2/result.bin"));
            (CompiledComposition _, CompositionRunResult zeroPreview, CompositionRunResult zeroBuild) =
                await RunOmittedFillSavedRuleAsync(v2, explicitZeroPath, source, workspace.PathFor("zero/result.bin"));

            Assert.True(previous.IsValid, string.Join("; ", previous.Issues));
            Assert.Empty(previous.Issues);
            Assert.False(current.IsValid);
            Assert.Null(current.Draft);
            Assert.Null(current.ExecutionIdentity);
            Assert.False(explicitRefusal.IsValid);
            Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, Assert.Single(current.Issues).Code);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(explicitRefusal.Issues, current.Issues, "Load.Issues"));
            AssertSavedRuleFillRunEqual(zeroPreview, preview);
            AssertSavedRuleFillRunEqual(zeroBuild, build);
            Assert.Equal(build.OutputBytes.ToArray(), preview.OutputBytes.ToArray());
            Comparison.CapturedOutput.WriteLine("Same-document IC execution blocked at parent admission: " + string.Join("; ", current.Issues));
        }
    }

    private static void AssertSavedRuleFillRunEqual(CompositionRunResult expected, CompositionRunResult actual)
    {
        AssertCtrlRamHostOutputsEqual(expected, actual);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.Issues, actual.Report.Issues, "Run.Issues"));
    }

    private static async Task<(CompiledComposition Composition, CompositionRunResult Preview, CompositionRunResult Build)>
        RunOmittedFillSavedRuleAsync(CompositionHostServices host, string rulePath, string sourcePath, string outputPath)
    {
        SavedRuleV2DraftLoadResult<GeneralMergeDraftState> loaded = host.SavedRuleAuthoring.LoadGeneralMergeSavedRule(
            "NT51950", rulePath, new Dictionary<string, string>(StringComparer.Ordinal) { ["source-bin"] = sourcePath });
        Assert.True(loaded.IsValid, string.Join("; ", loaded.Issues));
        Assert.Empty(loaded.Issues);
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(loaded.Draft);
        Assert.Equal((byte)0, draft.OutputInitializer.FillByte);
        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            new CanonicalTestContext(host), "NT51950", draft,
            SavedRuleV121ParentBindingCompatibilityTests.TrustedPublishedPolicy(loaded), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        Assert.Empty(prepared.Issues);
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompiledComposition composition = Assert.IsType<ResolvedCapability>(session.ExactCapability).CompiledComposition;
        Assert.Equal((byte)0, composition.Plan.OutputInitialization.FillByte);
        CompositionRunResult preview = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new Dictionary<string, string>(StringComparer.Ordinal), build: false),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        CompositionRunResult build = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new Dictionary<string, string>(StringComparer.Ordinal), build: true,
                outputPath: outputPath), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        Assert.True(preview.Succeeded, CompositionRunReportJson.Serialize(preview));
        Assert.True(build.Succeeded, CompositionRunReportJson.Serialize(build));
        Assert.NotNull(build.CommittedOutputId);
        using FileStream committed = File.OpenRead(outputPath);
        using MemoryStream bytes = new();
        await committed.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        Assert.Equal(build.OutputBytes.ToArray(), bytes.ToArray());
        return (composition, preview, build);
    }
}
