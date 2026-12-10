// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares AB report capture and execution through both source owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Format routes retain complete output and report parity in Preview and Build.</summary>
        [Theory]
        [InlineData("NT51950", "single", 1, 0x84, AbMergeDpMode.Dummy, 0x80000, false)]
        [InlineData("NT51950", "single", 1, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x80000, true)]
        [InlineData("NT51950", "cascade", 3, 0x84, AbMergeDpMode.Normal, 0x100000, true)]
        [InlineData("NT51950", "cascade", 3, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Dummy, 0x100000, false)]
        [InlineData("NT51951", null, 2, 0x84, AbMergeDpMode.Dummy, 0x100000, true)]
        [InlineData("NT51951", null, 2, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x100000, false)]
        [InlineData("NT51950", "single", 1, 0x84, AbMergeDpMode.Dummy, 0x80000, true)]
        [InlineData("NT51950", "single", 1, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x80000, false)]
        [InlineData("NT51950", "cascade", 3, 0x84, AbMergeDpMode.Normal, 0x100000, false)]
        [InlineData("NT51950", "cascade", 3, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Dummy, 0x100000, true)]
        [InlineData("NT51951", null, 2, 0x84, AbMergeDpMode.Dummy, 0x100000, false)]
        [InlineData("NT51951", null, 2, SyntheticAbFormatFamily.PrimaryRaw, AbMergeDpMode.Normal, 0x100000, true)]
        public async Task AbFormatReportExecutionMatchesV2Async(string ic, string? topology, byte count,
            byte format, AbMergeDpMode mode, int dpLength, bool build)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("ab-format-source-report");
            bool synthetic = format == SyntheticAbFormatFamily.PrimaryRaw;
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false, synthetic);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true, synthetic);
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(format, count);
            Dictionary<string, byte[]> inputs = mode == AbMergeDpMode.Dummy
                ? new(StringComparer.Ordinal) { ["tp-a-input"] = tp, ["tp-b-input"] = tp }
                : new(StringComparer.Ordinal) { ["tp-a-input"] = tp, ["tp-b-input"] = tp, ["dp-ab-input"] = new byte[dpLength] };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompiledAuthoringSelectedInput[] selected = [.. inputs.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, paths[pair.Key], pair.Value))];

            CompositionRunResult expected = await ExecuteAbFormatReportAsync(v2, ic, topology, selected, mode,
                paths, build, workspace.PathFor("v2/result.bin"));
            CompositionRunResult actual = await ExecuteAbFormatReportAsync(current, ic, topology, selected, mode,
                paths, build, workspace.PathFor("ic/result.bin"));

            AssertCtrlRamHostOutputsEqual(expected, actual);
            Comparison.AssertReportProjectionEqual(
                Assert.IsType<JsonObject>(JsonNode.Parse(CompositionRunReportJson.Serialize(expected))),
                Assert.IsType<JsonObject>(JsonNode.Parse(CompositionRunReportJson.Serialize(actual))),
                Assert.IsType<ResolvedCapability>(expected.ResolvedCapability), Assert.IsType<ResolvedCapability>(actual.ResolvedCapability));
            AbMergeFormatRunSummary expectedSummary = Assert.IsType<AbMergeFormatRunSummary>(expected.Report.AbMergeFormat);
            AbMergeFormatRunSummary actualSummary = Assert.IsType<AbMergeFormatRunSummary>(actual.Report.AbMergeFormat);
            JsonObject expectedJson = Comparison.ExpectedAbFormatSummary(
                Assert.IsType<JsonObject>(JsonNode.Parse(JsonSerializer.Serialize(expectedSummary))),
                Assert.IsType<JsonObject>(JsonNode.Parse(JsonSerializer.Serialize(actualSummary))));
            Assert.Equal(expectedJson.ToJsonString(), JsonSerializer.Serialize(actualSummary));
            using JsonDocument json = JsonDocument.Parse(CompositionRunReportJson.Serialize(actual));
            Assert.Equal(expectedJson.ToJsonString(), JsonSerializer.Serialize(json.RootElement.GetProperty("AbMergeFormat")));
        }

        /// <summary>IC custody preserves every V2 map, family, reference, space and stamp refusal.</summary>
        [Theory]
        [InlineData("map")]
        [InlineData("family")]
        [InlineData("version")]
        [InlineData("hash")]
        [InlineData("input-sha")]
        [InlineData("input-length")]
        [InlineData("input-space")]
        [InlineData("missing-input")]
        [InlineData("swapped-primary")]
        [InlineData("copied-b-primary")]
        [InlineData("foreign-primary")]
        public async Task AbFormatReportRefusalsMatchV2Async(string scenario)
        {
            ArgumentNullException.ThrowIfNull(scenario);
            // The configurable synthetic format keeps a non-Common selection under every mutation.
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false, syntheticAbFormat: true);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true, syntheticAbFormat: true);
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(SyntheticAbFormatFamily.PrimaryRaw, 1);
            CompiledAuthoringSelectedInput[] inputs = [new("tp-a-input", "a.bin", tp), new("tp-b-input", "b.bin", tp)];
            (CompiledComposition expectedComposition, AbMergeFormatSelection expectedSelection, InputArtifactBinding[] expectedBindings) =
                await CaptureAbReportAsync(v2, inputs);
            (CompiledComposition actualComposition, AbMergeFormatSelection actualSelection, InputArtifactBinding[] actualBindings) =
                await CaptureAbReportAsync(current, inputs);

            AbMergeFormatSelection expected = MutateAbReportSelection(expectedSelection, actualSelection, scenario);
            AbMergeFormatSelection actual = MutateAbReportSelection(actualSelection, expectedSelection, scenario);
            expectedBindings = MutateAbReportBindings(expectedBindings, scenario);
            actualBindings = MutateAbReportBindings(actualBindings, scenario);

            _ = Assert.Throws<InvalidOperationException>(() => AbMergeFormatRunSummary.Create(expected, expectedComposition, expectedBindings));
            _ = Assert.Throws<InvalidOperationException>(() => AbMergeFormatRunSummary.Create(actual, actualComposition, actualBindings));
        }
    }

    private static async Task<CompositionRunResult> ExecuteAbFormatReportAsync(CompositionHostServices host,
        string ic, string? topology, CompiledAuthoringSelectedInput[] inputs, AbMergeDpMode mode,
        Dictionary<string, string> paths, bool build, string outputPath)
    {
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), ic, topology, inputs, mode, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot snapshot = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await host.AbMergeAuthoring.GetActionReadinessAsync(snapshot, TestContext.Current.CancellationToken));
        Assert.Empty(readiness.Preview.Blockers);
        Assert.Empty(readiness.Build.Blockers);
        return await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(snapshot, paths, build,
            outputPath: build ? outputPath : null, previewOutputFileName: build ? null : "result.bin", actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
    }

    private static async Task<(CompiledComposition Composition, AbMergeFormatSelection Selection, InputArtifactBinding[] Bindings)>
        CaptureAbReportAsync(CompositionHostServices host, CompiledAuthoringSelectedInput[] inputs)
    {
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51950", "single", inputs, AbMergeDpMode.Dummy,
            TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        CompiledComposition composition = Assert.IsType<ResolvedCapability>(session.ExactCapability).CompiledComposition;
        (AbMergeFormatSelection? selection, IReadOnlyList<CompositionIssue> issues) =
            await ((AbMergeAuthoringExperience)host.AbMergeAuthoring).AssessAcceptedFormatAsync(session, TestContext.Current.CancellationToken);
        Assert.Empty(issues);
        (InputArtifactBinding[] bindings, _) = AcceptedSessionExecutionInputs.CreateBindings(composition, session);
        return (composition, Assert.IsType<AbMergeFormatSelection>(selection), bindings);
    }

    private static AbMergeFormatSelection MutateAbReportSelection(AbMergeFormatSelection selection,
        AbMergeFormatSelection foreign, string scenario)
    {
        return scenario switch
        {
            "map" => selection with { MapId = "wrong-map" },
            "family" => selection with { FamilyId = "wrong-family" },
            "version" => selection with { FamilyVersion = "0.0.0" },
            "hash" => selection with { FamilyContentHash = new string('0', 64) },
            "swapped-primary" => selection with { TpAPrimary = selection.TpBPrimary, TpBPrimary = selection.TpAPrimary },
            "copied-b-primary" => selection with { TpAPrimary = selection.TpBPrimary },
            "foreign-primary" => selection with { TpAPrimary = foreign.TpAPrimary },
            _ => selection,
        };
    }

    private static InputArtifactBinding[] MutateAbReportBindings(InputArtifactBinding[] bindings, string scenario)
    {
        if (scenario is "input-sha" or "input-length" or "input-space")
        {
            InputArtifactBinding original = bindings[0];
            FileStamp stamp = original.AcceptedContentStamp!.Value;
            bindings[0] = new(scenario == "input-space" ? "wrong-space" : original.AddressSpaceId,
                original.BindingId, original.ArtifactId, original.OriginalFileName, original.ArtifactClass,
                new FileStamp(stamp.AcceptedLength + (scenario == "input-length" ? 1 : 0),
                    scenario == "input-sha" ? new string('0', 64) : stamp.Sha256));
        }
        return scenario == "missing-input" ? [] : bindings;
    }
}
