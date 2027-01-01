// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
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
    // Equivalence is limited to DP/TP selections without the optional current ldc-input.
    // LDC declaration differences are pinned separately in IcContractProjection.LdcPins.cs.
    // End-flag TP-area fallback is a separate current behavior, outside historical equivalence.
    // Q291 removes the exact 256k route; a captured 256k DP now uses the 512k template with a size warning.
    // Current Preview/Build agreement below does not establish historical output-byte parity.

    /// <summary>Exercises the historical input contract through the current public host.</summary>
    public sealed partial class Group05
    {
        /// <summary>Accepted boundaries and warnings survive Load, Preview and delivered Build.</summary>
        [Theory]
        [InlineData("baseline", null)]
        [InlineData("uppercase-extension", null)]
        [InlineData("dp-256k", "DP_NONSTANDARD_SIZE_WARNING")]
        [InlineData("dp-1024k", null)]
        [InlineData("dp-minimum", "DP_NONSTANDARD_SIZE_WARNING")]
        [InlineData("dp-nonstandard", "DP_NONSTANDARD_SIZE_WARNING")]
        [InlineData("dp-uniform-zero", "DP_UNIFORM_CONTENT_WARNING")]
        [InlineData("dp-uniform-ff", "DP_UNIFORM_CONTENT_WARNING")]
        [InlineData("dp-uniform-5a", "DP_UNIFORM_CONTENT_WARNING")]
        [InlineData("tp-long", null)]
        [InlineData("count-one", null)]
        [InlineData("count-two", null)]
        [InlineData("count-max", null)]
        public async Task Nt51951HistoricalAcceptedInputChecksReachPreviewAndBuild(string scenario, string? warning)
        {
            ArgumentNullException.ThrowIfNull(scenario);
            using var workspace = TempWorkspace.Create("nt51951-input-checks");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            if (scenario == "uppercase-extension")
            {
                paths["dp-input"] = workspace.Write("uppercase-dp.BIN", bytes["dp-input"]);
                paths["tp-input"] = workspace.Write("uppercase-tp.BIN", bytes["tp-input"]);
            }
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
            ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
            string[] expectedCodes = warning is null ? [] : [warning];
            (string Code, string Severity)[] expectedFindings = warning is null ? [] : [(warning, "warning")];
            Assert.Equal(expectedFindings, Nt51951Findings(session));
            Assert.All(session.InputSlotStatuses, static status => Assert.False(status.BlocksBuild));
            Assert.DoesNotContain(session.InputSlotStatuses, static status => status.SlotId == "ldc-input" && status.SelectedPathHint is not null);
            CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, new RunDestination.Preview()),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
            string output = workspace.PathFor(preview.OutputFileName);
            Assert.False(File.Exists(output));
            CompositionRunResult build = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, new RunDestination.Loose(OutputTarget.FromPath(output))),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

            Assert.Equal(CompositionExecutionStatus.Succeeded, preview.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, build.Status);
            Assert.Equal(expectedCodes, preview.Report.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(expectedCodes, build.Report.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
            Assert.All(preview.Report.Issues, static issue => Assert.Equal("warning", issue.Severity));
            Assert.All(build.Report.Issues, static issue => Assert.Equal("warning", issue.Severity));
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
        [InlineData("tp-uniform-5a", "firmware-config.chip-count-unreadable")]
        [InlineData("count-zero", "firmware-config.chip-count-required")]
        [InlineData("marker-missing", "firmware-config.chip-count-unreadable")]
        [InlineData("version-bar-invalid", "firmware-config.chip-count-unreadable")]
        [InlineData("dp-extension", "input.inspection.extension-not-accepted")]
        [InlineData("tp-extension", "input.inspection.extension-not-accepted")]
        public async Task Nt51951HistoricalRefusedInputChecksBlockPreviewAndBuild(string scenario, string issueCode)
        {
            ArgumentNullException.ThrowIfNull(scenario);
            ArgumentNullException.ThrowIfNull(issueCode);
            using var workspace = TempWorkspace.Create("nt51951-input-refusals");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            string slot = scenario == "dp-extension" ? "dp-input" : "tp-input";
            if (scenario.EndsWith("-extension", StringComparison.Ordinal))
            {
                paths[slot] = workspace.Write(slot + ".txt", bytes[slot]);
            }
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.False(prepared.Succeeded);
            Assert.Equal([issueCode], prepared.Issues.Select(static issue => issue.Code).Distinct());
            Assert.All(prepared.Issues, static issue => Assert.Equal("error", issue.Severity));
            if (scenario.StartsWith("tp-uniform-", StringComparison.Ordinal))
            {
                (string Code, string Severity)[] expectedFindings = [("TP_UNIFORM_CONTENT_WARNING", "warning"), (issueCode, "error")];
                Assert.Equal(expectedFindings,
                    Nt51951Findings(Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot)));
            }
            await AssertNt51951ActionsBlockedAsync(host, prepared, workspace);
        }

        /// <summary>No selected input can produce either an executable Preview request or a Build request.</summary>
        [Fact]
        public async Task Nt51951HistoricalNoSelectedInputChecksBlockPreviewAndBuild()
        {
            using var workspace = TempWorkspace.Create("nt51951-no-inputs");
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();
            AuthoringSessionState session = new(ExperienceIds.StandardMerge);

            ArgumentException exception = Assert.Throws<ArgumentException>(() =>
                host.StandardMergeAuthoring.PrepareSession(session, "NT51951", []));

            Assert.Equal("inputs", exception.ParamName);
            Assert.Null(session.CurrentSnapshot);
            AssertNt51951RequestsRequireSnapshot(session.CurrentSnapshot, workspace);
            Assert.False(File.Exists(workspace.PathFor("result.bin")));
        }

        /// <summary>The exact DP/TP contracts retain the historical decimal read ceiling without a large file.</summary>
        [Theory]
        [InlineData("dp-input", 0x80000 + 16)]
        [InlineData("tp-input", 100_000_000)]
        public async Task Nt51951HistoricalReadLimitRemainsBoundedByOneHundredMillionBytes(string addressSpaceId, long expectedMaximum)
        {
            ArgumentNullException.ThrowIfNull(addressSpaceId);
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
            CompiledAuthoringSelectedInput[] inputs = [.. bytes.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Key + ".bin", pair.Value))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();
            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);
            ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);

            Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
            Assert.NotNull(session.ExactCapability);
            // The historical resolver caps at decimal 100 MB; compiled DP additionally pins
            // the accepted source-envelope length plus one 16-byte footer, while TP has source-view coverage only.
            Assert.Equal(100_000_000, CompiledInputArtifactInspectionService.MaximumContentReadBytes);
            Assert.Equal(expectedMaximum, CompiledInputArtifactInspectionService.ResolveMaximumContentReadBytes(
                session.ExactCapability.CompiledComposition, addressSpaceId));
        }

        /// <summary>Build rechecks changed paths while Preview retains the immutable accepted DP/TP bytes.</summary>
        [Theory]
        [InlineData("dp-input")]
        [InlineData("tp-input")]
        public async Task Nt51951HistoricalChangedFileRefusesBuildAndPreservesPreview(string slot)
        {
            ArgumentNullException.ThrowIfNull(slot);
            using var workspace = TempWorkspace.Create("nt51951-changed-input");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();
            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);
            Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
            ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
            CompositionRunResult before = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, new RunDestination.Preview()),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
            // Change a byte inside the copied range: TP output copies [0xA000, 0x37000), DP output copies from offset 0.
            int changedOffset = slot == "tp-input" ? 0xA000 : 0;
            bytes[slot][changedOffset] ^= 0x5A;
            Assert.Equal(paths[slot], workspace.Write(Path.GetRelativePath(workspace.Root, paths[slot]), bytes[slot]));

            CompositionRunResult after = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(session, new RunDestination.Preview()),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
            CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("result.bin")))), new CompositionRunProgressFeed(),
                    TestContext.Current.CancellationToken));

            Assert.Equal(CompositionExecutionStatus.Succeeded, before.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, after.Status);
            Assert.Equal(before.OutputBytes.ToArray(), after.OutputBytes.ToArray());
            CompositionIssue issue = Assert.Single(refusal.Issues);
            Assert.Equal("input.artifact.content-snapshot-mismatch", issue.Code);
            Assert.Equal("error", issue.Severity);
            Assert.Equal(slot, issue.OperationId);
            Assert.False(File.Exists(workspace.PathFor("result.bin")));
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
            using var workspace = TempWorkspace.Create("nt51951-required-inputs");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Where(pair => unreadable || pair.Key != slot)
                .Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value,
                    unreadable && pair.Key == slot ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(bytes[pair.Key])))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.False(prepared.Succeeded);
            Assert.Equal(unreadable, Assert.Single(prepared.Selection.Slots, item => item.SlotId == slot).IsSelected);
            if (unreadable && slot == "tp-input")
            {
                Assert.Equal(["input.inspection.source-unreadable"], prepared.Issues.Select(static issue => issue.Code));
            }
            await AssertNt51951ActionsBlockedAsync(host, prepared, workspace);
        }

        /// <summary>An empty BIN is refused with a length issue, and neither Preview nor Build can run.</summary>
        [Theory]
        [InlineData("dp-empty")]
        [InlineData("tp-empty")]
        public async Task Nt51951EmptyInputChecksBlockPreviewAndBuild(string scenario)
        {
            ArgumentNullException.ThrowIfNull(scenario);
            using var workspace = TempWorkspace.Create("nt51951-empty-inputs");
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs(scenario);
            CompiledAuthoringSelectedInput[] inputs = [.. bytes.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Key + ".bin", pair.Value))];
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();

            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951", inputs);

            Assert.False(prepared.Succeeded);
            Assert.Contains(prepared.Issues, static issue =>
                issue.Code is CompositionIssueCodes.InputSourceViewIncomplete
                    or CompositionIssueCodes.InputAddressSpaceLengthMismatch);
            await AssertNt51951ActionsBlockedAsync(host, prepared, workspace);
        }

        /// <summary>Repeated singleton selections fail before a session can authorize execution.</summary>
        [Theory]
        [InlineData("dp-input")]
        [InlineData("tp-input")]
        public async Task Nt51951HistoricalDuplicateInputChecksRejectSelection(string slot)
        {
            ArgumentNullException.ThrowIfNull(slot);
            Dictionary<string, byte[]> bytes = Nt51951CheckInputs("baseline");
            using var workspace = TempWorkspace.Create("nt51951-duplicate-inputs");
            CompiledAuthoringSelectedInput selected = new(slot, slot + ".bin", bytes[slot]);
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();
            AuthoringSessionState session = new(ExperienceIds.StandardMerge);

            ArgumentException exception = Assert.Throws<ArgumentException>(() => host.StandardMergeAuthoring.PrepareSession(
                session, "NT51951", [selected, selected]));

            Assert.Equal("inputs", exception.ParamName);
            Assert.Null(session.CurrentSnapshot);
            AssertNt51951RequestsRequireSnapshot(session.CurrentSnapshot, workspace);
        }
    }

    private static (string Code, string Severity)[] Nt51951Findings(ActiveSessionSnapshot session)
    {
        return [.. session.InputSlotStatuses.SelectMany(static status => status.Inspection?.Findings ?? [])
            .Select(static finding => (Code: finding.Identity.IssueCode, finding.Severity)).Distinct()
            .OrderBy(static finding => finding.Code, StringComparer.Ordinal)];
    }

    private static async Task AssertNt51951ActionsBlockedAsync(CompositionHostServices host,
        CompiledAuthoringSessionPreparation prepared, TempWorkspace workspace)
    {
        if (prepared.Snapshot is null)
        {
            Assert.Null(prepared.Selection.Catalog.Routes.SingleOrDefault()?.ExactCapability);
        }
        await AssertNt51951SnapshotActionsBlockedAsync(host, prepared.Snapshot, workspace);
    }

    private static async Task AssertNt51951SnapshotActionsBlockedAsync(CompositionHostServices host,
        ActiveSessionSnapshot? session, TempWorkspace workspace)
    {
        if (session is not null)
        {
            Assert.False(session.HasCurrentInputInspection);
            _ = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                _ = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, new RunDestination.Preview()),
                    new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
            _ = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                _ = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("result.bin")))), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        }
        else
        {
            AssertNt51951RequestsRequireSnapshot(session, workspace);
        }
        Assert.False(File.Exists(workspace.PathFor("result.bin")));
    }

    private static void AssertNt51951RequestsRequireSnapshot(ActiveSessionSnapshot? snapshot,
        TempWorkspace workspace)
    {
        // Without a snapshot, both actions are refused at request admission, before ExecuteAsync.
        ArgumentNullException preview = Assert.Throws<ArgumentNullException>(() =>
            new AcceptedCompositionExecutionRequest(snapshot!, new RunDestination.Preview()));
        ArgumentNullException build = Assert.Throws<ArgumentNullException>(() =>
            new AcceptedCompositionExecutionRequest(snapshot!, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("result.bin")))));
        Assert.Equal("acceptedSession", preview.ParamName);
        Assert.Equal("acceptedSession", build.ParamName);
    }

    private static Dictionary<string, byte[]> Nt51951CheckInputs(string scenario)
    {
        Dictionary<string, byte[]> bytes = V2StandardMergeGoldenTestSupport.ReadInputs(
            V2StandardMergeGoldenTestSupport.ReadGoldenCase("51951", "51951-dp-512k").GetProperty("inputs"));
        byte[] tp = bytes["tp-input"];
        // Frozen TP-input coordinates from 742052913d5eb0526beac318bd1a6afe320f5f12:
        // profile end flag [0x36FFC, 0x37000), Backup start 0x36000;
        // FirmwareConfigLayout version +0x000, version bar +0x001, chip count +0x017.
        // Do not derive the mutation locations from the current reader or layout constants.
        const int start = 0x36000;
        const int chipNumberOffset = 0x017;
        const int firmwareVersionBarOffset = 0x001;
        Assert.Equal([0x00, 0x4E, 0x56, 0x54], tp[0x36FFC..0x37000]);
        Assert.Equal(unchecked((byte)~tp[start]), tp[start + firmwareVersionBarOffset]);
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
            case "dp-uniform-5a": bytes["dp-input"].AsSpan(0, 0xA000).Fill(0x5A); break;
            case "tp-uniform-zero": tp.AsSpan(0xA000, 0x2D000).Clear(); break;
            case "tp-uniform-ff": tp.AsSpan(0xA000, 0x2D000).Fill(0xFF); break;
            case "tp-uniform-5a": tp.AsSpan(0xA000, 0x2D000).Fill(0x5A); break;
            case "count-zero": tp[start + chipNumberOffset] = 0; break;
            case "count-one": tp[start + chipNumberOffset] = 1; break;
            case "count-two": tp[start + chipNumberOffset] = 2; break;
            case "count-max": tp[start + chipNumberOffset] = 255; break;
            case "marker-missing": tp.AsSpan(0x36FFC, 4).Clear(); break;
            case "version-bar-invalid": tp[start + firmwareVersionBarOffset] = tp[start]; break;
            case "baseline":
            case "uppercase-extension":
            case "dp-extension":
            case "tp-extension": break;
            default: throw new ArgumentOutOfRangeException(nameof(scenario));
        }
        return bytes;
    }
}
