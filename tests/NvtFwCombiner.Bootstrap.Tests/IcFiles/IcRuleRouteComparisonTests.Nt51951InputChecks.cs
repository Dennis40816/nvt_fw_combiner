// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the existing NT51951 TP/DP admission rules at public host boundaries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Accepted inputs retain complete load findings, Preview and delivered Build bytes.</summary>
    [Theory]
    [InlineData("baseline")]
    [InlineData("dp-256k")]
    [InlineData("dp-1024k")]
    [InlineData("dp-minimum")]
    [InlineData("dp-nonstandard")]
    [InlineData("dp-uniform-zero")]
    [InlineData("dp-uniform-ff")]
    [InlineData("tp-long")]
    [InlineData("count-one")]
    [InlineData("count-two")]
    [InlineData("count-max")]
    public async Task Nt51951AcceptedInputChecksMatchV2LoadPreviewAndBuild(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        using TempWorkspace workspace = TempWorkspace.Create("nt51951-input-checks");
        Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
            new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);
        CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

        Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
        AssertStandard5195xPreparationEqual(expected, actual);
        ActiveSessionSnapshot left = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
        ActiveSessionSnapshot right = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
        await AssertStandard5195xInspectionEqualAsync("NT51951", v2, current, paths, left.ExactCapability, right.ExactCapability);
        AssertNt51951ExpectedWarning(scenario, left);
        CompositionRunResult expectedPreview = await v2.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(left, paths, false), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        CompositionRunResult actualPreview = await current.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(right, paths, false), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        _ = Directory.CreateDirectory(workspace.PathFor("v2"));
        _ = Directory.CreateDirectory(workspace.PathFor("ic"));
        CompositionRunResult expectedBuild = await v2.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(left, paths, true, outputPath: workspace.PathFor("v2/result.bin")),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        CompositionRunResult actualBuild = await current.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(right, paths, true, outputPath: workspace.PathFor("ic/result.bin")),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        AssertCtrlRamHostOutputsEqual(expectedPreview, actualPreview);
        AssertCtrlRamHostOutputsEqual(expectedBuild, actualBuild);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedPreview.Report.Issues, actualPreview.Report.Issues, "Preview.Issues"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedBuild.Report.Issues, actualBuild.Report.Issues, "Build.Issues"));
        Assert.Equal(actualPreview.OutputBytes.ToArray(), actualBuild.OutputBytes.ToArray());
        Assert.Equal(expectedBuild.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor("v2/result.bin")));
        Assert.Equal(actualBuild.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor("ic/result.bin")));
    }

    /// <summary>Refused inputs retain all public issues and cannot reach Preview or write a Build.</summary>
    [Theory]
    [InlineData("dp-short", "profile.v2.plan.invalid-view")]
    [InlineData("tp-short", CompositionIssueCodes.InputSourceViewIncomplete)]
    [InlineData("tp-uniform-zero", FirmwareConfigChipCountDiagnostics.UnreadableIssueCode)]
    [InlineData("tp-uniform-ff", FirmwareConfigChipCountDiagnostics.UnreadableIssueCode)]
    [InlineData("count-zero", FirmwareConfigChipCountDiagnostics.RequiredIssueCode)]
    [InlineData("marker-missing", FirmwareConfigChipCountDiagnostics.UnreadableIssueCode)]
    [InlineData("version-bar-invalid", FirmwareConfigChipCountDiagnostics.UnreadableIssueCode)]
    [InlineData("dp-extension", InputArtifactInspectionIssueCodes.ExtensionNotAccepted)]
    [InlineData("tp-extension", InputArtifactInspectionIssueCodes.ExtensionNotAccepted)]
    public async Task Nt51951RefusedInputChecksMatchV2LoadPreviewAndBuild(string scenario, string issueCode)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(issueCode);
        using TempWorkspace workspace = TempWorkspace.Create("nt51951-input-refusals");
        Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        string slot = scenario == "dp-extension" ? "dp-input" : "tp-input";
        if (scenario.EndsWith("-extension", StringComparison.Ordinal))
        {
            paths[slot] = workspace.Write(slot + ".txt", bytes[slot]);
        }
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
            new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);
        CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

        Assert.False(expected.Succeeded);
        Assert.Equal(expected.Succeeded, actual.Succeeded);
        Assert.Equal(expected.SessionIssue, actual.SessionIssue);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Load.Issues"));
        AssertNt51951RefusalContains(expected, issueCode, scenario);
        await AssertNt51951BlockedActionsEqualAsync(v2, expected, current, actual, paths, workspace);
        Assert.False(File.Exists(workspace.PathFor("v2.bin")));
        Assert.False(File.Exists(workspace.PathFor("ic.bin")));
    }

    /// <summary>
    /// An empty file does not reach a typed refusal on the V2 profile source today: payload construction throws.
    /// The switch keeps that boundary behaviour, so both sources must fail in the same way.
    /// </summary>
    [Theory]
    [InlineData("dp-empty")]
    [InlineData("tp-empty")]
    public async Task Nt51951EmptyInputsFailTheSameWayAsV2(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        using TempWorkspace workspace = TempWorkspace.Create("nt51951-empty-inputs");
        Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
            new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        ArgumentException expected = Assert.Throws<ArgumentException>(() => v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs));
        ArgumentException actual = Assert.Throws<ArgumentException>(() => current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs));

        Assert.Equal(expected.Message, actual.Message);
        Assert.Equal(expected.ParamName, actual.ParamName);
    }

    private static void AssertNt51951RefusalContains(CompiledAuthoringSessionPreparation preparation, string issueCode, string scenario)
    {
        string?[] codes = [.. preparation.Issues.Select(static issue => issue.Code),
            .. preparation.Snapshot?.InputSlotStatuses.Select(static status => status.InspectionIssueCode) ?? []];
        Assert.Contains(issueCode, codes);
        if (scenario.StartsWith("tp-uniform-", StringComparison.Ordinal))
        {
            AuthoringInputSlotStatus tp = Assert.Single(Assert.IsType<ActiveSessionSnapshot>(preparation.Snapshot).InputSlotStatuses,
                static status => status.SlotId == "tp-input");
            Assert.Contains(Assert.IsType<CompiledInputArtifactInspectionResult>(tp.Inspection).Findings,
                static finding => finding.Identity.IssueCode == "TP_UNIFORM_CONTENT_WARNING");
        }
    }

    /// <summary>Required TP/DP slots cannot be omitted or admitted without captured content.</summary>
    [Theory]
    [InlineData("dp-input", false)]
    [InlineData("tp-input", false)]
    [InlineData("dp-input", true)]
    [InlineData("tp-input", true)]
    public async Task Nt51951RequiredInputChecksMatchV2(string slot, bool unreadable)
    {
        ArgumentNullException.ThrowIfNull(slot);
        using TempWorkspace workspace = TempWorkspace.Create("nt51951-required-inputs");
        Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Where(pair => unreadable || pair.Key != slot)
            .Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value,
                unreadable && pair.Key == slot ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(bytes[pair.Key])))];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);
        CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Required.Issues"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Selection.Slots, actual.Selection.Slots, "Required.Slots"));
        await AssertNt51951IncompleteActionsEqualAsync(v2, expected, current, actual, paths, workspace);
        Assert.False(File.Exists(workspace.PathFor("v2.bin")));
        Assert.False(File.Exists(workspace.PathFor("ic.bin")));
    }

    /// <summary>Repeated singleton TP/DP selections keep the same V2 boundary refusal.</summary>
    [Theory]
    [InlineData("dp-input")]
    [InlineData("tp-input")]
    public async Task Nt51951DuplicateInputChecksMatchV2(string slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
        CompiledAuthoringSelectedInput selected = new(slot, slot + ".bin", bytes[slot]);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        ArgumentException expected = Assert.Throws<ArgumentException>(() => v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", [selected, selected]));
        ArgumentException actual = Assert.Throws<ArgumentException>(() => current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", [selected, selected]));

        Assert.Equal(expected.Message, actual.Message);
        Assert.Equal(expected.ParamName, actual.ParamName);
    }

    private static async Task AssertNt51951IncompleteActionsEqualAsync(CompositionHostServices v2,
        CompiledAuthoringSessionPreparation expected, CompositionHostServices current,
        CompiledAuthoringSessionPreparation actual, Dictionary<string, string> paths, TempWorkspace workspace)
    {
        if (expected.Snapshot is null)
        {
            Assert.Null(actual.Snapshot);
            Assert.Null(expected.Inspection);
            Assert.Null(actual.Inspection);
            return;
        }
        await AssertNt51951BlockedActionsEqualAsync(v2, expected, current, actual, paths, workspace);
    }

    private static async Task AssertNt51951BlockedActionsEqualAsync(CompositionHostServices v2,
        CompiledAuthoringSessionPreparation expected, CompositionHostServices current,
        CompiledAuthoringSessionPreparation actual, Dictionary<string, string> paths, TempWorkspace workspace)
    {
        if (expected.Snapshot is not { } left)
        {
            Assert.Null(actual.Snapshot);
            // A failed DP compilation publishes no session: neither action can be requested.
            Assert.NotEmpty(expected.Issues);
            return;
        }
        ActiveSessionSnapshot right = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
        AssertStandard5195xPreparationEqual(expected, actual);
        Assert.False(left.HasCurrentInputInspection);
        Assert.False(right.HasCurrentInputInspection);
        InvalidOperationException expectedPreview = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            _ = await v2.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(left, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        InvalidOperationException actualPreview = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            _ = await current.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(right, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        InvalidOperationException expectedBuild = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            _ = await v2.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(left, paths, true,
                outputPath: workspace.PathFor("v2.bin")), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        InvalidOperationException actualBuild = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            _ = await current.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(right, paths, true,
                outputPath: workspace.PathFor("ic.bin")), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.Equal(expectedPreview.Message, actualPreview.Message);
        Assert.Equal(expectedBuild.Message, actualBuild.Message);
    }

    private static void AssertNt51951ExpectedWarning(string scenario, ActiveSessionSnapshot session)
    {
        string? code = scenario switch
        {
            "dp-uniform-zero" or "dp-uniform-ff" => "DP_UNIFORM_CONTENT_WARNING",
            "dp-minimum" or "dp-nonstandard" => "DP_NONSTANDARD_SIZE_WARNING",
            _ => null,
        };
        if (code is not null)
        {
            Assert.Contains(session.InputSlotStatuses, status => status.InspectionIssueCode == code && !status.BlocksBuild);
        }
    }

    private static Dictionary<string, byte[]> Nt51951CheckInputs(string scenario)
    {
        Dictionary<string, byte[]> bytes = V2StandardMergeGoldenTestSupport.ReadInputs(
            V2StandardMergeGoldenTestSupport.ReadGoldenCase("51951").GetProperty("inputs"));
        byte[] tp = bytes["tp-input"];
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(tp, out FirmwareConfigMetadata metadata, out _));
        int start = checked((int)metadata.StructureStart);
        switch (scenario)
        {
            case "dp-empty": bytes["dp-input"] = []; break;
            case "dp-short": bytes["dp-input"] = bytes["dp-input"][..0x36FFF]; break;
            case "dp-256k": bytes["dp-input"] = bytes["dp-input"][..0x40000]; break;
            case "dp-1024k": bytes["dp-input"] = [.. bytes["dp-input"], .. new byte[0x80000]]; break;
            case "dp-minimum": bytes["dp-input"] = bytes["dp-input"][..0x37000]; break;
            case "dp-nonstandard": bytes["dp-input"] = bytes["dp-input"][..0x40001]; break;
            case "tp-empty": bytes["tp-input"] = []; break;
            case "tp-short": bytes["tp-input"] = tp[..0x36FFF]; break;
            case "tp-long": bytes["tp-input"] = [.. tp, 0x5A]; break;
            case "dp-uniform-zero": bytes["dp-input"].AsSpan(0, 0xA000).Clear(); break;
            case "dp-uniform-ff": bytes["dp-input"].AsSpan(0, 0xA000).Fill(0xFF); break;
            case "tp-uniform-zero": tp.AsSpan(0xA000, 0x2D000).Clear(); break;
            case "tp-uniform-ff": tp.AsSpan(0xA000, 0x2D000).Fill(0xFF); break;
            case "count-zero": tp[start + FirmwareConfigLayout.ChipNumberOffset] = 0; break;
            case "count-one": tp[start + FirmwareConfigLayout.ChipNumberOffset] = 1; break;
            case "count-two": tp[start + FirmwareConfigLayout.ChipNumberOffset] = 2; break;
            case "count-max": tp[start + FirmwareConfigLayout.ChipNumberOffset] = 255; break;
            case "marker-missing": tp.AsSpan(0x36FFC, 4).Clear(); break;
            case "version-bar-invalid": tp[start + FirmwareConfigLayout.FirmwareVersionBarOffset] = tp[start]; break;
            case "baseline":
            case "dp-extension":
            case "tp-extension": break;
            default: throw new ArgumentOutOfRangeException(nameof(scenario));
        }
        return bytes;
    }
}
