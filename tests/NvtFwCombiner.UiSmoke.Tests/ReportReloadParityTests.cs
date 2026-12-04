// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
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
            JsonNode.Parse(CompositionRunReportJson.Serialize(expected))!.AsObject());
        JsonObject right = DeliveredReportComparison.NormalizeDeliveredReport(
            JsonNode.Parse(CompositionRunReportJson.Serialize(actual))!.AsObject());
        // The loader validates this already-normalized fingerprint as SHA-256.
        // Use the V2 report's valid value on both sides instead of the display placeholder.
        CapabilityRunSummary capability = Assert.IsType<CapabilityRunSummary>(expected.Report.Capability);
        left["Capability"]!["CapabilityFingerprint"] = capability.CapabilityFingerprint;
        right["Capability"]!["CapabilityFingerprint"] = capability.CapabilityFingerprint;
        Assert.Multiple(
            () => Assert.Equal(expected.OutputBytes.ToArray(), actual.OutputBytes.ToArray()),
            () => AssertReloadedProjectionEqual(left.ToJsonString(), right.ToJsonString(), ShellLanguage.English),
            () => AssertReloadedProjectionEqual(left.ToJsonString(), right.ToJsonString(), ShellLanguage.ChineseTraditional));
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
