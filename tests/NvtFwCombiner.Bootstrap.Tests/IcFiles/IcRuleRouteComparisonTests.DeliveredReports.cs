// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete persisted reports, TP preview and direct inspection results.</summary>
public sealed partial class IcRuleRouteComparisonTests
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
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        JsonObject expected = await BuildDeliveryAsync(v2, workspace, "v2", ic, topology, tp, tp, includeA);
        JsonObject actual = await BuildDeliveryAsync(current, workspace, "ic", ic, topology, tp, tp, includeA);

        using JsonDocument expectedRead = JsonDocument.Parse(expected.ToJsonString());
        using JsonDocument actualRead = JsonDocument.Parse(actual.ToJsonString());
        Assert.Equal(CompositionRunReportJson.ReadCompleteness.Recognized,
            CompositionRunReportJson.AssessReadCompleteness(expectedRead.RootElement, TestContext.Current.CancellationToken));
        Assert.Equal(CompositionRunReportJson.ReadCompleteness.Recognized,
            CompositionRunReportJson.AssessReadCompleteness(actualRead.RootElement, TestContext.Current.CancellationToken));
        AssertReportProjectionEqual(expected, actual);
        AssertReportProjectionEqual(JsonNode.Parse(File.ReadAllText(workspace.PathFor("v2/report.json")))!.AsObject(),
            JsonNode.Parse(File.ReadAllText(workspace.PathFor("ic/report.json")))!.AsObject());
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
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CliRunResult expected = await CliTestHarness.RunAbAsync(v2,
            ["preview", .. options, "--report", workspace.PathFor("v2.json")], TestContext.Current.CancellationToken);
        CliRunResult actual = await CliTestHarness.RunAbAsync(current,
            ["preview", .. options, "--report", workspace.PathFor("ic.json")], TestContext.Current.CancellationToken);

        Assert.True(expected.ExitCode == 0, expected.Error + expected.Output);
        Assert.True(actual.ExitCode == 0, actual.Error + actual.Output);
        Assert.Empty(expected.Error);
        Assert.Empty(actual.Error);
        AssertReportProjectionEqual(JsonNode.Parse(File.ReadAllText(workspace.PathFor("v2.json")))!.AsObject(),
            JsonNode.Parse(File.ReadAllText(workspace.PathFor("ic.json")))!.AsObject());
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
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, inputs, TestContext.Current.CancellationToken);
        FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, inputs, TestContext.Current.CancellationToken);

        Assert.True(expected.IsContentStable);
        Assert.Equal(3, expected.InspectionsById.Count);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual, "Inspection"));
    }

    private static void AssertReportProjectionEqual(JsonObject expected, JsonObject actual)
    {
        JsonObject left = NormalizeDeliveredReport(expected);
        JsonObject right = NormalizeDeliveredReport(actual);
        Assert.True(JsonNode.DeepEquals(left, right), $"V2 report: {left}\nIC report: {right}");
    }

    private static JsonObject NormalizeDeliveredReport(JsonObject source)
    {
        JsonObject report = source.DeepClone().AsObject();
        // The run instant and the random nonce differ on every run. The workflow and action prefix must still match.
        string runId = report["RunId"]!.GetValue<string>();
        int nonceStart = runId.LastIndexOf('-');
        int timestampStart = runId.LastIndexOf('-', nonceStart - 1);
        Assert.Matches("^-[0-9A-Fa-f]+$", runId[nonceStart..]);
        report["RunId"] = runId[..timestampStart] + "-<instant>-<nonce>";
        // Each host captures its own run and naming instants.
        NormalizeRecordedString(report, "StartedAtUtc", "<instant>");
        NormalizeRecordedString(report, "CompletedAtUtc", "<instant>");
        // These fingerprints bind distinct firmware sources, not different output semantics.
        NormalizeRecordedString(report, "CompilationFingerprint", "<source>");
        if (report["Capability"] is JsonObject capability)
        {
            NormalizeRecordedString(capability, "CapabilityFingerprint", "<source>");
        }
        if (report["OutputNaming"] is JsonObject naming)
        {
            NormalizeRecordedString(naming, "ResolvedAtUtc", "<instant>");
            if (naming["Admission"] is JsonObject admission)
            {
                NormalizeRecordedString(admission, "CompilationFingerprint", "<source>");
                NormalizeRecordedString(admission, "ResolutionToken", "<source-publication>");
            }
        }
        // Only the absolute delivery destination differs; keep every delivered name and receipt field.
        if (report["BundleDelivery"] is JsonObject delivery)
        {
            NormalizeRecordedString(delivery, "ResolvedDirectory", "<delivery>");
        }
        foreach (JsonNode? operation in report["Operations"]!.AsArray())
        {
            foreach (JsonNode? value in operation!["ExecutedCommands"]!.AsArray())
            {
                // Expanded staging paths differ per process; preserve executable, argv order and relative names.
                JsonObject command = value!.AsObject();
                string staging = command["WorkingDirectory"]!.GetValue<string>();
                JsonArray arguments = command["Arguments"]!.AsArray();
                for (int index = 0; index < arguments.Count; index++)
                {
                    arguments[index] = arguments[index]!.GetValue<string>().Replace(staging, "<staging>", StringComparison.Ordinal);
                }
                command["WorkingDirectory"] = "<staging>";
            }
        }
        return report;
    }

    private static void NormalizeRecordedString(JsonObject parent, string property, string replacement)
    {
        // Preserve absent/null fields and reject changed value types instead of masking schema drift.
        if (parent[property] is JsonValue value)
        {
            _ = value.GetValue<string>();
            parent[property] = replacement;
        }
    }
}
