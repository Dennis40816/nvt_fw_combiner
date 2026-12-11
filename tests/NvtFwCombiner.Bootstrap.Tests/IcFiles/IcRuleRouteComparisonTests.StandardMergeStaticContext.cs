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
    /// <summary>Gets the fixed Standard declarations shared by preparation and consumer regressions.</summary>
    public static TheoryData<string, string, string> StaticStandardMergeCases()
    {
        TheoryData<string, string, string> rows = [];
        rows.Add("NT51917", "51927", "nt51927-gen-flash");
        rows.Add("NT51919", "51929", "nt51929-gen-flash");
        rows.Add("NT51923", "51923", "nt51923-gen-flash");
        rows.Add("NT51926", "51926", "nt51926-gen-flash");
        rows.Add("NT51927", "51927", "nt51927-gen-flash");
        rows.Add("NT51929", "51929", "nt51929-gen-flash");
        rows.Add("NT51932", "51929", "nt51929-gen-flash");
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>A first preparation retains its published capability and finishes with the V2 result.</summary>
        [Theory]
        [MemberData(nameof(StaticStandardMergeCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        [InlineData("NT51928", "51928", "nt51928-gen-flash")]
        public async Task StandardMergePublishedCapabilityPreparationMatchesV2(string ic, string referenceIc, string caseId)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            using TempWorkspace workspace = TempWorkspace.Create("standard-published-preparation");
            _ = await Comparison.PreparePublishedStandardMergeAsync(ic, referenceIc, workspace, caseId);
        }
    }

    private async Task<(CompositionHostServices V2, CompositionHostServices Current,
        ActiveSessionSnapshot Expected, ActiveSessionSnapshot Actual, Dictionary<string, string> Paths)>
        PreparePublishedStandardMergeAsync(string ic, string referenceIc, TempWorkspace workspace, string caseId)
    {
        JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc, caseId);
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
        ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
        ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
        ResolvedCapability left = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
        ResolvedCapability right = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
        Assert.Empty(NeutralPlanComparison.Compare(left.CompiledComposition.Plan, right.CompiledComposition.Plan));
        return (v2, current, expectedSession, actualSession, paths);
    }
}
