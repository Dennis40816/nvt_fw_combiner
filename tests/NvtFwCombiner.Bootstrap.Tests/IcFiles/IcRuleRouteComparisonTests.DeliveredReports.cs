// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete persisted reports, TP preview and direct inspection results.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Compares every persisted report field with only explicit execution provenance normalized.</summary>
        [Theory]
        [InlineData("NT51929", null, 1, true)]
        [InlineData("NT51950", "cascade", 3, false)]
        [InlineData("NT51951", null, 2, false)]
        public async Task DeliveredRunReportsMatchV2Async(string ic, string? topology, byte count, bool includeA)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("report-source-parity");
            string tp = workspace.Write("tp.bin", DeliveryTp(ic, count));
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            (JsonObject expected, ResolvedCapability expectedPublication) = await BuildDeliveryAsync(v2, workspace, "v2", ic, topology, tp, tp, includeA);
            (JsonObject actual, ResolvedCapability actualPublication) = await BuildDeliveryAsync(current, workspace, "ic", ic, topology, tp, tp, includeA);

            using JsonDocument expectedRead = JsonDocument.Parse(expected.ToJsonString());
            using JsonDocument actualRead = JsonDocument.Parse(actual.ToJsonString());
            Assert.Equal(CompositionRunReportJson.ReadCompleteness.Recognized,
                CompositionRunReportJson.AssessReadCompleteness(expectedRead.RootElement, TestContext.Current.CancellationToken));
            Assert.Equal(CompositionRunReportJson.ReadCompleteness.Recognized,
                CompositionRunReportJson.AssessReadCompleteness(actualRead.RootElement, TestContext.Current.CancellationToken));
            Comparison.AssertReportProjectionEqual(expected, actual, expectedPublication, actualPublication);
            Comparison.AssertReportProjectionEqual(JsonNode.Parse(File.ReadAllText(workspace.PathFor("v2/report.json")))!.AsObject(),
                JsonNode.Parse(File.ReadAllText(workspace.PathFor("ic/report.json")))!.AsObject(), expectedPublication, actualPublication);
        }

        /// <summary>Preview reports keep the full V2 projection independently of bundle Build reports.</summary>
        [Theory]
        [InlineData("NT51929", null, 1)]
        [InlineData("NT51950", "cascade", 3)]
        [InlineData("NT51951", null, 2)]
        public async Task TpPreviewReportsMatchV2Async(string ic, string? topology, byte count)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("preview-report-source-parity");
            string tp = workspace.Write("tp.bin", DeliveryTp(ic, count));
            string[] options = DeliveryArguments(ic, topology, tp, tp, false);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            string reportPath = workspace.PathFor("preview.json");
            CliChoiceRecordingExecution expectedExecution = new(v2.CompositionExecution);
            CliChoiceRecordingExecution actualExecution = new(current.CompositionExecution);
            CliRunResult expected = await CliTestHarness.RunAbAsync(v2,
                ["preview", .. options, "--report", reportPath], TestContext.Current.CancellationToken, expectedExecution);
            JsonObject expectedReport = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
            CliRunResult actual = await CliTestHarness.RunAbAsync(current,
                ["preview", .. options, "--report", reportPath], TestContext.Current.CancellationToken, actualExecution);

            Assert.True(expected.ExitCode == 0, expected.Error + expected.Output);
            Assert.True(actual.ExitCode == 0, actual.Error + actual.Output);
            Assert.Equal(expected, actual);
            Comparison.AssertReportProjectionEqual(expectedReport, JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject(),
                Assert.IsType<ResolvedCapability>(Assert.Single(expectedExecution.Requests).AcceptedSession.ExactCapability),
                Assert.IsType<ResolvedCapability>(Assert.Single(actualExecution.Requests).AcceptedSession.ExactCapability));
            Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
        }

        /// <summary>Direct inspection compares complete generic and AB TP results without dropping differing metadata.</summary>
        [Theory]
        [InlineData("NT51929", null, 1)]
        [InlineData("NT51950", "cascade", 3)]
        [InlineData("NT51951", null, 2)]
        public async Task DeliveredTpDirectInspectionMatchesV2Async(string ic, string? topology, byte count)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("inspection-source-parity");
            string tp = workspace.Write("tp.bin", DeliveryTp(ic, count));
            FirmwareInspectionSnapshotInput[] inputs =
            [
                new("direct", tp),
                new("tp-a", tp, AbMergeAddressSpaceId: CompositionAddressSpaceIds.TpAInput,
                    AbMergeTopologyToken: topology, AbMergeDpMode: AbMergeDpMode.Dummy),
                new("tp-b", tp, AbMergeAddressSpaceId: CompositionAddressSpaceIds.TpBInput,
                    AbMergeTopologyToken: topology, AbMergeDpMode: AbMergeDpMode.Dummy),
            ];
            (CompositionHostServices v2, CompositionHostServices current) = await Comparison.MetadataBatchHostsAsync();

            FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                ic, inputs, TestContext.Current.CancellationToken);
            FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                ic, inputs, TestContext.Current.CancellationToken);

            Assert.True(expected.IsContentStable);
            Assert.Equal(3, expected.InspectionsById.Count);
            Assert.Equal(expected.IsContentStable, actual.IsContentStable);
            Assert.Equal(expected.FileStamps, actual.FileStamps);
            Assert.Equal(expected.UnstableFilePaths, actual.UnstableFilePaths);
            Assert.Equal(expected.InspectionsById.Keys.Order(StringComparer.Ordinal), actual.InspectionsById.Keys.Order(StringComparer.Ordinal));
            Assert.All(expected.InspectionsById, pair =>
                Comparison.AssertDeliveredInspectionEqual(pair.Value, actual.InspectionsById[pair.Key], v2, current));
        }
    }

    private void AssertReportProjectionEqual(JsonObject expected, JsonObject actual,
        ResolvedCapability expectedPublication, ResolvedCapability actualPublication, byte[]? expectedOutput = null)
    {
        JsonObject left = DeliveredReportComparison.NormalizeDeliveredReport(expected, expectedPublication);
        JsonObject right = DeliveredReportComparison.NormalizeDeliveredReport(actual, actualPublication);
        if (actualPublication.Identity.WorkflowId == ExperienceIds.StandardMerge &&
            actualPublication.Identity.IcId is "NT51950" or "NT51951")
        {
            NeutralPlanComparison.AssertStandardOverlayPlan(expectedPublication.CompiledComposition.Plan,
                actualPublication.CompiledComposition.Plan);
            byte[] primary = expectedOutput ?? File.ReadAllBytes(Path.Combine(
                expected["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>(),
                expected["Output"]!["FileName"]!.GetValue<string>()));
            ApplyStandardOverlayReport(left, primary);
        }
        if (left["AbMergeFormat"] is JsonObject summary)
        {
            left["AbMergeFormat"] = ExpectedAbFormatSummary(summary, Assert.IsType<JsonObject>(right["AbMergeFormat"]));
        }
        DeliveredReportComparison.AssertEqual(left, right, "Report");
    }

    private static void ApplyStandardOverlayReport(JsonObject expected, byte[] outputBytes)
    {
        const string id = "overlay-selected-inputs";
        const string reason = "Overlay all selected immutable inputs at their own addresses.";
        JsonArray operations = expected["Operations"]!.AsArray();
        Assert.Equal(2, operations.Count);
        Assert.Equal("copy-dp-container", operations[0]!["OperationId"]!.GetValue<string>());
        Assert.Equal("overlay-tp", operations[1]!["OperationId"]!.GetValue<string>());
        JsonObject operation = operations[0]!.DeepClone().AsObject();
        operation["OperationId"] = id;
        operation["Kind"] = "ExclusiveMerge";
        operation["SourceSpaceId"] = null;
        operation["SourceRange"] = null;
        operation["Reason"] = reason;
        ExclusiveMergeSlot[] slots =
        [
            new("dp-input", "dp-input", new ByteRange(0, outputBytes.Length), new ByteRange(0, outputBytes.Length)),
            new("tp-input", "tp-input", new ByteRange(0xA000, 0x2D000), new ByteRange(0xA000, 0x2D000)),
        ];
        operation["ExclusiveMergeSlots"] = JsonSerializer.SerializeToNode(slots);
        operation["ExclusiveMergeWriteRanges"] = new JsonArray(operation["TargetRange"]!.DeepClone());
        expected["Operations"] = new JsonArray(operation);
        JsonArray mutations = expected["Mutations"]!.AsArray();
        Assert.Equal(2, mutations.Count);
        JsonObject mutation = mutations[0]!.DeepClone().AsObject();
        byte[] blank = new byte[outputBytes.Length];
        Array.Fill(blank, (byte)0xFF);
        mutation["OperationId"] = id;
        mutation["Kind"] = "ExclusiveMerge";
        mutation["Reason"] = reason;
        mutation["ChangedByteCount"] = outputBytes.LongCount(static value => value != 0xFF);
        mutation["BeforeSha256"] = CanonicalSha256.Compute(blank);
        mutation["AfterSha256"] = CanonicalSha256.Compute(outputBytes);
        expected["Mutations"] = new JsonArray(mutation);
        if (expected["ImageInitialization"] is JsonObject initialization)
        {
            Assert.Equal(0, initialization["FillByte"]!.GetValue<int>());
            initialization["FillByte"] = 255;
        }
    }
}
