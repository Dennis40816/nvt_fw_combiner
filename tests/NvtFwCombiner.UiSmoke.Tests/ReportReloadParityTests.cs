// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measures the complete reopened report projection across the V2 and IC public hosts.</summary>
public sealed partial class ReportReloadParityTests(ReportReloadParityFixture fixture)
    : IClassFixture<ReportReloadParityFixture>
{
    private readonly ReportReloadParityFixture _fixture = fixture ?? throw new ArgumentNullException(nameof(fixture));

    /// <summary>All retained workflows reload the same report evidence in both supported UI languages.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, "NT51929", "nt51929-gen-flash", null, null)]
    [InlineData(ExperienceIds.StandardMerge, "NT51950", "51950-dp-256k", null, null)]
    [InlineData(ExperienceIds.AbMerge, "NT51929", "nt51929-ab-t05-d06", null, null)]
    [InlineData(ExperienceIds.AbMerge, "NT51950", "nt51950-ab-osd-d03t02-20260924", null, null)]
    [InlineData(ExperienceIds.CtrlRamReplace, "NT51929", "nt51929-andes-normal-cross-110us-to-115us-20260724",
        "reference-base", "normal-ctrlram-input")]
    [InlineData(ExperienceIds.CtrlRamReplace, "NT51950", "nt51950-fw200-single-auto-prj-676-20260717",
        "expected-output", "postbuild-normal-ctrlram")]
    public async Task ReloadedReportProjectionMatchesV2Async(
        string workflow, string ic, string caseId, string? referenceArtifactId, string? normalArtifactId)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(caseId);
        using TempWorkspace workspace = TempWorkspace.Create("report-reload-parity");
        Dictionary<string, string> paths = WriteInputs(workspace, workflow, caseId, referenceArtifactId, normalArtifactId);
        (CompositionHostServices v2, CompositionHostServices current) = await _fixture.Hosts;
        if (workflow == ExperienceIds.CtrlRamReplace && ic is "NT51917" or "NT51927")
        {
            ReplaceInputSlot master = Assert.Single(v2.CtrlRamAuthoring.GetDiscoveryDisplayFromAcceptedBase(
                ic, IcNumberSelectionTokens.SingleChip, File.ReadAllBytes(paths[CompositionSlotIds.ReplaceBase])).InputSlots,
                static slot => slot.RegionId is { } regionId &&
                    DynamicCtrlRamReplacementIds.GetRegionFamilyToken(regionId) == "NORMAL");
            string normalPath = paths["replace-ctrlram-normal"];
            _ = paths.Remove("replace-ctrlram-normal");
            paths.Add(master.SlotId, normalPath);
        }

        CompositionRunResult expected = await BuildReportAsync(v2, workflow, ic, paths, workspace.PathFor("v2/result.bin"));
        CompositionRunResult actual = await BuildReportAsync(current, workflow, ic, paths, workspace.PathFor("ic/result.bin"));

        JsonObject left = DeliveredReportComparison.NormalizeDeliveredReport(
            JsonNode.Parse(CompositionRunReportJson.Serialize(expected))!.AsObject(),
            Assert.IsType<ResolvedCapability>(expected.ResolvedCapability));
        JsonObject right = DeliveredReportComparison.NormalizeDeliveredReport(
            JsonNode.Parse(CompositionRunReportJson.Serialize(actual))!.AsObject(),
            Assert.IsType<ResolvedCapability>(actual.ResolvedCapability));
        if (workflow == ExperienceIds.StandardMerge && ic is "NT51950" or "NT51951")
        {
            DeliveredReportComparison.ApplyStandardOverlayReport(left, right, expected.OutputBytes.ToArray());
        }
        // The loader validates this already-normalized fingerprint as SHA-256.
        // Source identities were checked independently above; use a valid display-only placeholder.
        left["Capability"]!["CapabilityFingerprint"] = new string('0', 64);
        right["Capability"]!["CapabilityFingerprint"] = new string('0', 64);
        Assert.Multiple(
            () => Assert.Equal(expected.OutputBytes.ToArray(), actual.OutputBytes.ToArray()),
            () => AssertReloadedProjectionEqual(left.ToJsonString(), right.ToJsonString(), ShellLanguage.English),
            () => AssertReloadedProjectionEqual(left.ToJsonString(), right.ToJsonString(), ShellLanguage.ChineseTraditional));
    }

    /// <summary>Every normalized source fingerprint must match its own publication before comparison.</summary>
    [Theory]
    [InlineData("CompilationFingerprint")]
    [InlineData("Capability.CapabilityFingerprint")]
    [InlineData("OutputNaming.Admission.CompilationFingerprint")]
    public async Task NormalizationRejectsWrongWellFormedSourceFingerprintAsync(string property)
    {
        ArgumentNullException.ThrowIfNull(property);
        using TempWorkspace workspace = TempWorkspace.Create("report-source-refusal");
        const string workflow = ExperienceIds.StandardMerge;
        Dictionary<string, string> paths = WriteInputs(workspace, workflow, "nt51929-gen-flash", null, null);
        (CompositionHostServices v2, CompositionHostServices current) = await _fixture.Hosts;
        await AssertWrongSourceRefusedAsync(v2, workspace.PathFor("v2/result.bin"));
        await AssertWrongSourceRefusedAsync(current, workspace.PathFor("ic/result.bin"));

        async Task AssertWrongSourceRefusedAsync(CompositionHostServices host, string outputPath)
        {
            CompositionRunResult result = await BuildReportAsync(host, workflow, "NT51929", paths, outputPath);
            ResolvedCapability publication = Assert.IsType<ResolvedCapability>(result.ResolvedCapability);
            JsonObject report = JsonNode.Parse(CompositionRunReportJson.Serialize(result))!.AsObject();
            _ = DeliveredReportComparison.NormalizeDeliveredReport(report, publication);
            string[] path = property.Split('.');
            JsonObject parent = path.Length == 1 ? report : path.Length == 2
                ? report[path[0]]!.AsObject() : report[path[0]]![path[1]]!.AsObject();
            string original = parent[path[^1]]!.GetValue<string>();
            parent[path[^1]] = new string(original[0] == '0' ? '1' : '0', 64);

            _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
                DeliveredReportComparison.NormalizeDeliveredReport(report, publication));
        }
    }

    /// <summary>A nested evidence change fails at its property path rather than being normalized away.</summary>
    [Fact]
    public void ProjectionComparisonRetainsNestedDifferencePaths()
    {
        ReportReviewViewModel report = ReportReviewViewModel.FromJson(
            ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(), "report.json");
        JsonObject expected = JsonSerializer.SerializeToNode(report)!.AsObject();
        JsonObject actual = expected.DeepClone().AsObject();
        actual["OutputDifferences"]![0]!["Reason"] = "changed-evidence";

        Xunit.Sdk.XunitException failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
            DeliveredReportComparison.AssertEqual(expected, actual, "Reload"));

        Assert.Contains("Reload.OutputDifferences[0].Reason", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Reordering lazy report rows fails at their indexed property path.</summary>
    [Fact]
    public void ProjectionComparisonRetainsCollectionOrder()
    {
        ReportReviewViewModel report = ReportReviewViewModel.FromJson(
            ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 2, sectionCount: 1), "report.json");
        JsonObject expected = JsonSerializer.SerializeToNode(report)!.AsObject();
        JsonObject actual = expected.DeepClone().AsObject();
        JsonArray rows = actual["OutputDifferences"]!.AsArray();
        JsonNode first = rows[0]!.DeepClone();
        rows[0] = rows[1]!.DeepClone();
        rows[1] = first;

        Xunit.Sdk.XunitException failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
            DeliveredReportComparison.AssertEqual(expected, actual, "Reload"));

        Assert.Contains("Reload.OutputDifferences[0].", failure.Message, StringComparison.Ordinal);
    }

    private static void AssertReloadedProjectionEqual(string expected, string actual, ShellLanguage language)
    {
        ReportReviewViewModel left = ReportReviewViewModel.FromJson(expected, "report.json", language: language);
        ReportReviewViewModel right = ReportReviewViewModel.FromJson(actual, "report.json", language: language);
        Assert.False(left.IsEmpty);
        Assert.False(left.IsOutcomeUnknown);
        Assert.True(left.IsOutputCommitted);

        ReportPresentationViewModel leftLoader = new(() => ShellTextResources.For(language), static () => { });
        ReportPresentationViewModel rightLoader = new(() => ShellTextResources.For(language), static () => { });
        leftLoader.LoadReportJson(expected, "report.json");
        rightLoader.LoadReportJson(actual, "report.json");

        Assert.Equal(expected, leftLoader.LoadedReportJson);
        Assert.Equal(actual, rightLoader.LoadedReportJson);
        Assert.Multiple(
            () => AssertProjectionEqual(left, right, $"FromJson[{language}]"),
            () => AssertProjectionEqual(leftLoader.LoadedReport, rightLoader.LoadedReport, $"LoadReportJson[{language}]"),
            () => AssertProjectionEqual(left, leftLoader.LoadedReport, $"V2.Loader[{language}]"),
            () => AssertProjectionEqual(right, rightLoader.LoadedReport, $"IC.Loader[{language}]"));
    }

    private static void AssertProjectionEqual(ReportReviewViewModel expected, ReportReviewViewModel actual, string path)
    {
        // Serialize every public projection property, including all lazy rows and nested groups.
        // No selected-field signature or projection-specific exclusion can hide a new public property.
        DeliveredReportComparison.AssertEqual(JsonSerializer.SerializeToNode(expected), JsonSerializer.SerializeToNode(actual), path);
        DeliveredReportComparison.AssertEqual(JsonSerializer.SerializeToNode(expected.HexDiff.ViewportSnapshot),
            JsonSerializer.SerializeToNode(actual.HexDiff.ViewportSnapshot), path + ".HexDiff.ViewportSnapshot");
    }
}
