// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures AB input modes through both public hosts and the real processor.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Dummy and one physical TP in both Normal roles retain complete Preview and Build outputs.</summary>
        [Theory]
        [InlineData("NT51950", "single", 1, 0x84, AbMergeDpMode.Dummy, 0x80000)]
        [InlineData("NT51950", "single", 1, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Dummy, 0x80000)]
        [InlineData("NT51950", "cascade", 2, 0x84, AbMergeDpMode.Dummy, 0x100000)]
        [InlineData("NT51950", "cascade", 2, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Dummy, 0x100000)]
        [InlineData("NT51951", null, 1, 0x84, AbMergeDpMode.Dummy, 0x100000)]
        [InlineData("NT51951", null, 1, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Dummy, 0x100000)]
        [InlineData("NT51950", "single", 1, 0x84, AbMergeDpMode.Normal, 0x80000)]
        [InlineData("NT51950", "single", 1, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x80000)]
        [InlineData("NT51950", "cascade", 2, 0x84, AbMergeDpMode.Normal, 0x100000)]
        [InlineData("NT51950", "cascade", 2, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x100000)]
        [InlineData("NT51951", null, 1, 0x84, AbMergeDpMode.Normal, 0x100000)]
        [InlineData("NT51951", null, 1, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x100000)]
        public async Task MeasurementAbInputModesHostsMatchV2(string ic, string? topology, byte count, byte format,
            AbMergeDpMode mode, int dpLength)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("measure-ab-input-modes");
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(format, count);
            string tpA = workspace.Write("tp-a.bin", tp);
            string tpB = mode == AbMergeDpMode.Normal ? tpA : workspace.Write("tp-b.bin", tp);
            Dictionary<string, string> paths = new(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.TpAInput] = tpA,
                [CompositionAddressSpaceIds.TpBInput] = tpB,
            };
            if (mode == AbMergeDpMode.Normal)
            {
                paths.Add(CompositionAddressSpaceIds.DpAbInput, workspace.Write("dp.bin",
                    CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(dpLength, 0x39)));
                Assert.Equal(paths[CompositionAddressSpaceIds.TpAInput], paths[CompositionAddressSpaceIds.TpBInput]);
            }
            Comparison.CapturedOutput.WriteLine($"synthetic: existing format TP builder; {mode}; not Golden");

            _ = await Comparison.AssertMeasuredAbHostsEqualAsync(ic, topology, paths, mode, workspace,
                format == SyntheticAbFormatFamily.PrimaryRaw);
        }
    }

    private async Task<(CompositionRunResult Preview, CompositionRunResult Build)> AssertMeasuredAbHostsEqualAsync(
        string ic, string? topology, Dictionary<string, string> paths, AbMergeDpMode mode, TempWorkspace workspace,
        bool syntheticAbFormat)
    {
        CompositionHostServices v2 = await CtrlRamHostAsync(false, syntheticAbFormat);
        CompositionHostServices current = await CtrlRamHostAsync(true, syntheticAbFormat);
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(static pair =>
            new CompiledAuthoringSelectedInput(pair.Key, pair.Value, IcRuleGoldenExecutionTests.ReadPath(pair.Value)))];
        CompiledAuthoringSessionPreparation expected = await v2.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), ic, topology, inputs, mode,
            TestContext.Current.CancellationToken);
        CompiledAuthoringSessionPreparation actual = await current.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), ic, topology, inputs, mode,
            TestContext.Current.CancellationToken);
        Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
        Assert.True(actual.Succeeded, CompositionExecutionTestSupport.FormatIssues(actual.Issues));
        ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
        ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
        CapabilityActionReadinessSnapshot expectedReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await v2.AbMergeAuthoring.GetActionReadinessAsync(expectedSession, TestContext.Current.CancellationToken));
        CapabilityActionReadinessSnapshot actualReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await current.AbMergeAuthoring.GetActionReadinessAsync(actualSession, TestContext.Current.CancellationToken));
        Assert.Empty(expectedReadiness.Preview.Blockers);
        Assert.Empty(expectedReadiness.Build.Blockers);
        Assert.Empty(actualReadiness.Preview.Blockers);
        Assert.Empty(actualReadiness.Build.Blockers);

        (CompositionRunResult preview, CompositionRunResult build) = await AssertMeasuredAcceptedRunsEqualAsync(
            v2, expectedSession, current, actualSession, paths, workspace, expectedReadiness, actualReadiness);
        Assert.Contains(build.Report.Operations, static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.All(inputs, input => Assert.Equal(input.Bytes!.Value.ToArray(), IcRuleGoldenExecutionTests.ReadPath(input.SelectedPathHint)));
        return (preview, build);
    }

    private async Task<(CompositionRunResult Preview, CompositionRunResult Build)> AssertMeasuredAcceptedRunsEqualAsync(
        CompositionHostServices v2, ActiveSessionSnapshot expectedSession, CompositionHostServices current,
        ActiveSessionSnapshot actualSession, Dictionary<string, string> paths, TempWorkspace workspace,
        CapabilityActionReadinessSnapshot? expectedReadiness = null, CapabilityActionReadinessSnapshot? actualReadiness = null)
    {
        CompositionRunResult expectedPreview = await v2.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(expectedSession, paths, false, actionReadiness: expectedReadiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        CompositionRunResult actualPreview = await current.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(actualSession, paths, false, actionReadiness: actualReadiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        AssertCtrlRamHostOutputsEqual(expectedPreview, actualPreview);
        AssertReportProjectionEqual(JsonNode.Parse(CompositionRunReportJson.Serialize(expectedPreview))!.AsObject(),
            JsonNode.Parse(CompositionRunReportJson.Serialize(actualPreview))!.AsObject(),
            Assert.IsType<ResolvedCapability>(expectedPreview.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualPreview.ResolvedCapability), expectedPreview.OutputBytes.ToArray());
        string expectedDirectory = workspace.PathFor("v2");
        string actualDirectory = workspace.PathFor("ic");
        _ = Directory.CreateDirectory(expectedDirectory);
        _ = Directory.CreateDirectory(actualDirectory);
        CompositionRunResult expectedBuild = await v2.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(expectedSession, paths, true,
                automaticOutputDirectory: expectedDirectory, actionReadiness: expectedReadiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        CompositionRunResult actualBuild = await current.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(actualSession, paths, true,
                automaticOutputDirectory: actualDirectory, actionReadiness: actualReadiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        AssertCtrlRamHostOutputsEqual(expectedBuild, actualBuild);
        AssertReportProjectionEqual(JsonNode.Parse(CompositionRunReportJson.Serialize(expectedBuild))!.AsObject(),
            JsonNode.Parse(CompositionRunReportJson.Serialize(actualBuild))!.AsObject(),
            Assert.IsType<ResolvedCapability>(expectedBuild.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualBuild.ResolvedCapability), expectedBuild.OutputBytes.ToArray());
        Assert.Equal(expectedPreview.OutputBytes.ToArray(), expectedBuild.OutputBytes.ToArray());
        Assert.Equal(actualPreview.OutputBytes.ToArray(), actualBuild.OutputBytes.ToArray());
        Assert.Equal(expectedBuild.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(Path.Combine(expectedDirectory, expectedBuild.OutputFileName)));
        Assert.Equal(actualBuild.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(Path.Combine(actualDirectory, actualBuild.OutputFileName)));
        return (actualPreview, actualBuild);
    }
}
