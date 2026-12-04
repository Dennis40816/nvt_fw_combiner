// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Prepares Standard Merge sessions from the published capability of each fixed-capacity IC.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>
    /// A first preparation retains the published capability. A static IC context keeps no resolver map,
    /// and the preparation must still finish with the V2 result.
    /// </summary>
    [Theory]
    [InlineData("NT51917", "51927")]
    [InlineData("NT51919", "51929")]
    [InlineData("NT51923", "51923")]
    [InlineData("NT51926", "51926")]
    [InlineData("NT51927", "51927")]
    [InlineData("NT51928", "51928")]
    [InlineData("NT51929", "51929")]
    [InlineData("NT51932", "51929")]
    public async Task StandardMergePublishedCapabilityPreparationMatchesV2(string ic, string referenceIc)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(referenceIc);
        using TempWorkspace workspace = TempWorkspace.Create("standard-published-preparation");
        JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc);
        Dictionary<string, byte[]> bytes = V2StandardMergeGoldenTestSupport.ReadInputs(golden.GetProperty("inputs"));
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
            new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);
        CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);

        Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
        AssertStandard5195xPreparationEqual(expected, actual);
        ResolvedCapability left = Assert.IsType<ResolvedCapability>(
            Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot).ExactCapability);
        ResolvedCapability right = Assert.IsType<ResolvedCapability>(
            Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot).ExactCapability);
        Assert.Empty(NeutralPlanComparison.Compare(left.CompiledComposition.Plan, right.CompiledComposition.Plan));
    }
}
