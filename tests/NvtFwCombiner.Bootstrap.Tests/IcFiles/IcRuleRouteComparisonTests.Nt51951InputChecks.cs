// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcRuleRouteComparisonTests
{
    // Historical contract: 742052913d5eb0526beac318bd1a6afe320f5f12 (parent of
    // 9214da76db5c4be07e961726108ceb517985d0ce), NT51951 Standard Merge V2 profile,
    // CompiledInputArtifactInspectionService and CompiledAuthoringWorkflowService.
    // Expected issue codes are literals so a renamed/removed check cannot move the oracle.
    // Only the current public host is executed; no historical source is needed at runtime.

    /// <summary>Exercises the historical input contract through the current public host.</summary>
    public sealed partial class Group05
    {
        /// <summary>Accepted boundaries and warnings survive Load, Preview and delivered Build.</summary>
        [Theory]
        [InlineData("baseline", null)]
        [InlineData("dp-256k", null)]
        [InlineData("dp-1024k", null)]
        [InlineData("dp-minimum", "DP_NONSTANDARD_SIZE_WARNING")]
        [InlineData("dp-nonstandard", "DP_NONSTANDARD_SIZE_WARNING")]
        [InlineData("dp-uniform-zero", "DP_UNIFORM_CONTENT_WARNING")]
        [InlineData("dp-uniform-ff", "DP_UNIFORM_CONTENT_WARNING")]
        [InlineData("tp-long", null)]
        [InlineData("count-one", null)]
        [InlineData("count-two", null)]
        [InlineData("count-max", null)]
        public async Task Nt51951HistoricalAcceptedInputChecksReachPreviewAndBuild(string scenario, string? warning)
        {
            ArgumentNullException.ThrowIfNull(scenario);
            using TempWorkspace workspace = TempWorkspace.Create("nt51951-input-checks");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
            ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
            string[] expectedCodes = warning is null ? [] : [warning];
            Assert.Equal(expectedCodes, Nt51951FindingCodes(session));
            Assert.All(session.InputSlotStatuses, static status => Assert.False(status.BlocksBuild));
            CompositionRunResult preview = await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
            string output = workspace.PathFor(preview.OutputFileName);
            Assert.False(File.Exists(output));
            CompositionRunResult build = await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, paths, true, outputPath: output),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

            Assert.Equal(CompositionExecutionStatus.Succeeded, preview.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, build.Status);
            Assert.Equal(expectedCodes, preview.Report.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(expectedCodes, build.Report.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(preview.OutputBytes.ToArray(), build.OutputBytes.ToArray());
            Assert.Equal(build.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(output));
            Assert.Equal(bytes["dp-input"].Length, build.OutputBytes.Length);
            Assert.Equal(preview.OutputFileName, build.OutputFileName);
            Assert.Equal(preview.OutputSha256, build.OutputSha256);
        }

        /// <summary>Historical refusal codes remain visible and cannot authorize Preview or Build.</summary>
        [Theory]
        [InlineData("dp-short", "profile.v2.plan.invalid-view")]
        [InlineData("tp-short", "input.source-view.incomplete")]
        [InlineData("tp-uniform-zero", "firmware-config.chip-count-unreadable")]
        [InlineData("tp-uniform-ff", "firmware-config.chip-count-unreadable")]
        [InlineData("count-zero", "firmware-config.chip-count-required")]
        [InlineData("marker-missing", "firmware-config.chip-count-unreadable")]
        [InlineData("version-bar-invalid", "firmware-config.chip-count-unreadable")]
        [InlineData("dp-extension", "input.inspection.extension-not-accepted")]
        [InlineData("tp-extension", "input.inspection.extension-not-accepted")]
        public async Task Nt51951HistoricalRefusedInputChecksBlockPreviewAndBuild(string scenario, string issueCode)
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
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.False(prepared.Succeeded);
            Assert.Equal([issueCode], prepared.Issues.Select(static issue => issue.Code).Distinct());
            if (scenario.StartsWith("tp-uniform-", StringComparison.Ordinal))
            {
                string[] expectedFindings = ["TP_UNIFORM_CONTENT_WARNING", issueCode];
                Assert.Equal(expectedFindings.Order(StringComparer.Ordinal),
                    Nt51951FindingCodes(Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot)));
            }
            await AssertNt51951ActionsBlockedAsync(host, prepared, paths, workspace);
        }

        /// <summary>Both required slots remain necessary, including a selection whose bytes cannot be read.</summary>
        [Theory]
        [InlineData("dp-input", false)]
        [InlineData("tp-input", false)]
        [InlineData("dp-input", true)]
        [InlineData("tp-input", true)]
        public async Task Nt51951HistoricalRequiredInputChecksBlockPreviewAndBuild(string slot, bool unreadable)
        {
            ArgumentNullException.ThrowIfNull(slot);
            using TempWorkspace workspace = TempWorkspace.Create("nt51951-required-inputs");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Where(pair => unreadable || pair.Key != slot)
                .Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value,
                    unreadable && pair.Key == slot ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(bytes[pair.Key])))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.False(prepared.Succeeded);
            Assert.Equal(unreadable, Assert.Single(prepared.Selection.Slots, item => item.SlotId == slot).IsSelected);
            if (unreadable && slot == "tp-input")
            {
                Assert.Equal(["input.inspection.source-unreadable"], prepared.Issues.Select(static issue => issue.Code));
            }
            await AssertNt51951ActionsBlockedAsync(host, prepared, paths, workspace);
        }

        /// <summary>Empty payloads retain the historical exception rather than falsely accepting an input.</summary>
        [Theory]
        [InlineData("dp-empty")]
        [InlineData("tp-empty")]
        public async Task Nt51951HistoricalEmptyInputChecksRejectPayload(string scenario)
        {
            ArgumentNullException.ThrowIfNull(scenario);
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
            CompiledAuthoringSelectedInput[] inputs = [.. bytes.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Key + ".bin", pair.Value))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);
            AuthoringSessionState session = new(ExperienceIds.StandardMerge);

            _ = Assert.Throws<ArgumentException>(() => host.StandardMergeAuthoring.PrepareSession(session, "NT51951", inputs));

            Assert.False(session.CurrentSnapshot?.HasCurrentInputInspection ?? false);
        }

        /// <summary>Repeated singleton selections fail before a session can authorize execution.</summary>
        [Theory]
        [InlineData("dp-input")]
        [InlineData("tp-input")]
        public async Task Nt51951HistoricalDuplicateInputChecksRejectSelection(string slot)
        {
            ArgumentNullException.ThrowIfNull(slot);
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
            CompiledAuthoringSelectedInput selected = new(slot, slot + ".bin", bytes[slot]);
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);
            AuthoringSessionState session = new(ExperienceIds.StandardMerge);

            ArgumentException exception = Assert.Throws<ArgumentException>(() => host.StandardMergeAuthoring.PrepareSession(
                session, "NT51951", [selected, selected]));

            Assert.Equal("inputs", exception.ParamName);
            Assert.Null(session.CurrentSnapshot);
        }
    }

    private static string[] Nt51951FindingCodes(ActiveSessionSnapshot session)
    {
        return [.. session.InputSlotStatuses.SelectMany(static status => status.Inspection?.Findings ?? [])
            .Select(static finding => finding.Identity.IssueCode).Distinct().Order(StringComparer.Ordinal)];
    }

    private static async Task AssertNt51951ActionsBlockedAsync(CompositionHostServices host,
        CompiledAuthoringSessionPreparation prepared, Dictionary<string, string> paths, TempWorkspace workspace)
    {
        if (prepared.Snapshot is { } session)
        {
            Assert.False(session.HasCurrentInputInspection);
            _ = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                _ = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, paths, false),
                    new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
            _ = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                _ = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, paths, true,
                    outputPath: workspace.PathFor("result.bin")), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Null(prepared.Selection.Catalog.Routes.SingleOrDefault()?.ExactCapability);
        }
        Assert.False(File.Exists(workspace.PathFor("result.bin")));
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
