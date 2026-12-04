// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Extends retained-route Build reload coverage through the existing comparison owner.</summary>
public sealed partial class ReportReloadParityTests
{
    /// <summary>Single-chip full-flash and TP-work reports retain the complete bilingual V2 projection.</summary>
    [Theory]
    [InlineData("NT51917", "nt51927-fw141-single-auto-prj-529-20260717", "expected-output", "postbuild-normal-ctrlram")]
    [InlineData("NT51917", "nt51927-fw141-single-auto-prj-529-20260717", "tp-input", "postbuild-normal-ctrlram")]
    [InlineData("NT51919", "nt51929-fw200-single-auto-prj-594-20260717", "expected-output", "postbuild-normal-ctrlram")]
    [InlineData("NT51923", "nt51923-fw141-single-auto-prj-662-20260717", "expected-output", "postbuild-normal-ctrlram")]
    [InlineData("NT51923", "nt51923-fw141-single-auto-prj-662-20260717", "tp-input", "postbuild-normal-ctrlram")]
    [InlineData("NT51926", "nt51926-fw141-single-auto-prj-747-20260717", "expected-output", "postbuild-normal-ctrlram")]
    [InlineData("NT51926", "nt51926-fw141-single-auto-prj-747-20260717", "tp-input", "postbuild-normal-ctrlram")]
    [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", "expected-output", "normal-ctrlram-input")]
    [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", "tp-input", "normal-ctrlram-input")]
    [InlineData("NT51927", "nt51927-fw141-single-auto-prj-529-20260717", "expected-output", "postbuild-normal-ctrlram")]
    [InlineData("NT51927", "nt51927-fw141-single-auto-prj-529-20260717", "tp-input", "postbuild-normal-ctrlram")]
    [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", "expected-output", "postbuild-normal-ctrlram")]
    [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", "tp-input", "postbuild-normal-ctrlram")]
    [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", "expected-output", "normal-ctrlram-input")]
    [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", "tp-input", "normal-ctrlram-input")]
    public Task G4CtrlRamBuildReportReloadMatchesV2Async(
        string ic, string caseId, string referenceArtifactId, string normalArtifactId)
    {
        return ReloadedReportProjectionMatchesV2Async(
            ExperienceIds.CtrlRamReplace, ic, caseId, referenceArtifactId, normalArtifactId);
    }

    /// <summary>Generic Normal requests retain V2's refusal on routes requiring a Master-specific source.</summary>
    [Theory]
    [InlineData("NT51917", "expected-output")]
    [InlineData("NT51917", "tp-input")]
    [InlineData("NT51927", "expected-output")]
    [InlineData("NT51927", "tp-input")]
    public async Task G4CtrlRamUnavailableNormalSourceRefusalMatchesV2Async(string ic, string referenceArtifactId)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(referenceArtifactId);
        using TempWorkspace workspace = TempWorkspace.Create("report-reload-normal-refusal");
        Dictionary<string, string> paths = WriteInputs(workspace, ExperienceIds.CtrlRamReplace,
            "nt51927-fw141-single-auto-prj-529-20260717", referenceArtifactId, "postbuild-normal-ctrlram");
        Dictionary<string, byte[]> bytes = paths.ToDictionary(static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value), StringComparer.Ordinal);
        (CompositionHostServices v2, CompositionHostServices current) = await _fixture.Hosts;
        AuthoringSessionState expectedState = new(ExperienceIds.CtrlRamReplace);
        AuthoringSessionState actualState = new(ExperienceIds.CtrlRamReplace);

        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            expectedState, ic, IcNumberSelectionTokens.SingleChip, paths, bytes);
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            actualState, ic, IcNumberSelectionTokens.SingleChip, paths, bytes);

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.Contains(expected.Issues, static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamSourceUnavailable);
        Assert.Contains(expected.Issues, static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput);
        DeliveredReportComparison.AssertEqual(JsonSerializer.SerializeToNode(expected.Issues),
            JsonSerializer.SerializeToNode(actual.Issues), "Preparation.Issues");
        Assert.Null(expected.AcceptedSession);
        Assert.Null(actual.AcceptedSession);
        Assert.Null(expectedState.CurrentSnapshot);
        Assert.Null(actualState.CurrentSnapshot);
        Assert.Empty(Directory.EnumerateFiles(workspace.Root, "*.bin", SearchOption.TopDirectoryOnly));
    }

    /// <summary>Enumerates formal AB aliases and canonical 512 KiB format witnesses without copying their identifiers.</summary>
    public static TheoryData<string, string> G4AbMergeBuildReloadCases()
    {
        TheoryData<string, string> rows = [];
        rows.Add("NT51919", "nt51929-ab-t05-d06");
        rows.Add("NT51932", "nt51929-ab-t05-d06");
        using JsonDocument manifest = CanonicalGoldenTestData.LoadDirectWorkflowManifest(ExperienceIds.AbMerge);
        foreach (JsonElement golden in manifest.RootElement.GetProperty("cases").EnumerateArray().Where(static golden =>
            golden.GetProperty("ic").GetString() == "51950" &&
            golden.GetProperty("inputs").GetProperty(CompositionAddressSpaceIds.DpAbInput).GetProperty("size").GetInt64() == 0x80000))
        {
            rows.Add("NT51950", Assert.IsType<string>(golden.GetProperty("caseId").GetString()));
        }
        return rows;
    }

    /// <summary>Formal AB aliases and the remaining canonical single-chip formats reload through both owners.</summary>
    [Theory]
    [MemberData(nameof(G4AbMergeBuildReloadCases))]
    public Task G4AbMergeBuildReportReloadMatchesV2Async(string ic, string caseId)
    {
        return ReloadedReportProjectionMatchesV2Async(ExperienceIds.AbMerge, ic, caseId, null, null);
    }

    /// <summary>Canonical Standard inputs retain full report projections, including source tails and LDC evidence.</summary>
    [Theory]
    [InlineData("NT51917", "nt51927-gen-flash")]
    [InlineData("NT51919", "nt51929-gen-flash")]
    [InlineData("NT51923", "nt51923-gen-flash")]
    [InlineData("NT51926", "nt51926-gen-flash")]
    [InlineData("NT51927", "nt51927-gen-flash")]
    [InlineData("NT51928", "nt51928-gen-flash")]
    [InlineData("NT51932", "nt51932-gen-flash")]
    [InlineData("NT51951", "51951-dp-512k")]
    public Task G4StandardMergeBuildReportReloadMatchesV2Async(string ic, string caseId)
    {
        return ReloadedReportProjectionMatchesV2Async(ExperienceIds.StandardMerge, ic, caseId, null, null);
    }
}
