using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Contracts.Reports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReportProjectionConcurrencyTests
{
    /// <summary>Live typed reports and reopened JSON reports project the same review evidence.</summary>
    [Fact]
    public void LiveTypedReportProjectionMatchesPersistedJsonProjection()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        string json = CompositionRunReportJson.Serialize(result);
        var persisted = ReportReviewViewModel.FromJson(
            json,
            "persisted report",
            result.CommittedOutputId,
            ShellLanguage.English,
            result.InspectionSnapshot,
            TestContext.Current.CancellationToken);
        var live = ReportReviewViewModel.FromReportCancellable(
            result.Report,
            "live report",
            result.CommittedOutputId,
            result.InspectionSnapshot,
            ShellLanguage.English,
            TestContext.Current.CancellationToken);

        Assert.Equal(persisted.ProfileId, live.ProfileId);
        Assert.Equal(persisted.IcId, live.IcId);
        Assert.Equal(persisted.ModeId, live.ModeId);
        Assert.Equal(persisted.ExperienceId, live.ExperienceId);
        Assert.Equal(persisted.CompositionKind, live.CompositionKind);
        Assert.Equal(persisted.RunId, live.RunId);
        Assert.Equal(persisted.StartedAtUtc, live.StartedAtUtc);
        Assert.Equal(persisted.Subtitle, live.Subtitle);
        Assert.Equal(persisted.Status, live.Status);
        Assert.Equal(persisted.Output, live.Output);
        Assert.Equal(persisted.OutputFileName, live.OutputFileName);
        Assert.Equal(persisted.OutputSize, live.OutputSize);
        Assert.Equal(persisted.OutputCommitmentLabel, live.OutputCommitmentLabel);
        Assert.Equal(persisted.OutputSha256, live.OutputSha256);
        Assert.Equal(persisted.Inputs.Select(ToReportLineSignature), live.Inputs.Select(ToReportLineSignature));
        Assert.Equal(persisted.Operations.Select(ToReportLineSignature), live.Operations.Select(ToReportLineSignature));
        foreach (ReportReviewViewModel report in new[] { live, persisted })
        {
            Assert.Equal("100. report-diff", Assert.Single(report.StepOperations).Title);
            Assert.Equal(["100", "200", "300", "400"], report.OperationFlow.Select(node => node.Number));
            ReportOperationFlowNodeViewModel step = report.OperationFlow[2];
            Assert.Equal("100. report-diff", step.Title);
            Assert.Equal("report-diff", step.Meta);
            Assert.Equal("output-image 0x3E020-0x3E021 (len 0x2)", step.Detail);
            Assert.Equal("OK", step.Status);
        }
        Assert.Equal(persisted.Mutations.Select(ToReportLineSignature), live.Mutations.Select(ToReportLineSignature));
        Assert.Equal(persisted.Issues.Select(ToReportLineSignature), live.Issues.Select(ToReportLineSignature));
        Assert.Equal(
            persisted.OutputDifferenceGroups.Select(static group => (group.Title, group.Detail, group.Status)),
            live.OutputDifferenceGroups.Select(static group => (group.Title, group.Detail, group.Status)));
        Assert.Equal(
            persisted.OutputDifferenceSummaryRows.Select(static row => (row.Label, row.Count, row.Status, row.Detail)),
            live.OutputDifferenceSummaryRows.Select(static row => (row.Label, row.Count, row.Status, row.Detail)));
        Assert.Equal(0, live.MaterializedOutputDifferenceCount);
        Assert.Equal(
            persisted.OutputDifferences.Select(ToReportLineSignature),
            live.OutputDifferences.Select(ToReportLineSignature));
        Assert.Equal(persisted.HexDiff.HasDifferenceWorkspace, live.HexDiff.HasDifferenceWorkspace);
        Assert.Equal(persisted.HexDiff.TotalRowCount, live.HexDiff.TotalRowCount);
        Assert.Equal(persisted.HexDiff.TotalByteCount, live.HexDiff.TotalByteCount);
    }

    /// <summary>
    /// Typed and persisted reports are read into one model, so every projected property matches for a report that
    /// carries commands, provenance, input diagnostics, semantic labels and replay bytes.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RichTypedReportProjectsExactlyLikeItsPersistedJson(bool traditionalChinese)
    {
        ShellLanguage language = traditionalChinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        CompositionRunResult result = CreateRichReportResult();
        ReportReviewViewModel live = ReportReviewViewModel.FromReportCancellable(
            result.Report, "report", null, null, language, TestContext.Current.CancellationToken);
        ReportReviewViewModel reopened = ReportReviewViewModel.FromJson(
            CompositionRunReportJson.Serialize(result), "report", null, language, cancellationToken: TestContext.Current.CancellationToken);

        DeliveredReportComparison.AssertEqual(
            JsonSerializer.SerializeToNode(reopened), JsonSerializer.SerializeToNode(live), "Report");
        Assert.Equal(
            reopened.HexDiff.Ranges.Select(static range => (range.Reason, range.Status, range.Replay?.AfterSha256)),
            live.HexDiff.Ranges.Select(static range => (range.Reason, range.Status, range.Replay?.AfterSha256)));
        Assert.Contains(live.HexDiff.Ranges, static range => range.Replay is not null);
    }

    /// <summary>Changing language preserves the live or reopened review, including plan and runtime numbering.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LanguageChangesPreserveOperationAndPostbuildEvidence(bool reopen)
    {
        const string source = "build report";
        const string artifact = @"C:\output\out.bin";
        CompositionRunResult result = CreateRichReportResult();
        string json = CompositionRunReportJson.Serialize(result);
        CancellationToken token = TestContext.Current.CancellationToken;
        var text = ShellTextResources.For(ShellLanguage.English);
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        var live = ReportReviewViewModel.FromReportCancellable(
            result.Report, source, artifact, result.InspectionSnapshot, text.Language, token);
        reports.PublishGeneratedReport(live, json, "Build", show: false);
        if (reopen)
        {
            await reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(Assert.Single(reports.ReportHistoryEntries));
        }

        long storedBytes = reports.ReportHistoryTotalBytes;
        foreach (ShellLanguage language in new[] { ShellLanguage.ChineseTraditional, ShellLanguage.English })
        {
            text = ShellTextResources.For(language);
            reports.ApplyLanguageChanged();
            await (reports.RelocalizationTask ?? Task.CompletedTask);

            ReportReviewViewModel report = reports.LoadedReport;
            Assert.Equal(json, reports.LoadedReportJson);
            Assert.Equal(json, Assert.Single(reports.ExportReportHistory()).ReportJson);
            Assert.Equal(storedBytes, reports.ReportHistoryTotalBytes);
            Assert.Same(reopen ? null : result.InspectionSnapshot, report.InspectionSnapshot);
            Assert.Equal(0, report.MaterializedOutputDifferenceCount);
            Assert.Empty(report.StepOperations);
            Assert.Equal(["100", "200", "300", "400", "500"], report.OperationFlow.Select(node => node.Number));
            ReportOperationFlowNodeViewModel process = report.OperationFlow[2];
            Assert.Equal(text.Get("ReportFlowPostbuildRefresh"), process.Title);
            Assert.Equal(text.Get("ReportPostbuildRefresh"), process.Meta);
            Assert.Equal("output-image 0x0-0xFF (len 0x100)", process.Detail);
            Assert.Equal("Failed", process.Status);
            Assert.Equal(text.Get("ReportFlowOnePostbuildCommand"), report.OperationFlow[3].Detail);
            Assert.Equal("Failed", report.OperationFlow[3].Status);
            Assert.Equal(["1.00", "2.01"], report.PostbuildInvocations.Select(row => row.Number));
            ReportPostbuildInvocationViewModel plan = report.PostbuildInvocations[0];
            Assert.Equal("1. copy-a", plan.OperationTitle);
            Assert.Equal(text.Get("ReportProfilePlan"), plan.Title);
            Assert.Equal("tool.exe -a", plan.ArgumentListEvidence);
            Assert.Equal(text.Get("ReportNoRuntimeInvocation"), plan.WorkingDirectoryDetail);
            ReportPostbuildInvocationViewModel runtime = report.PostbuildInvocations[1];
            Assert.Equal($"2. {text.Get("ReportPostbuildRefresh")}", runtime.OperationTitle);
            Assert.Equal(text.Get("ReportRuntimeInvocation"), runtime.Title);
            Assert.Equal(text.Format("ReportWorkingDirectory", @"C:\work"), runtime.WorkingDirectoryDetail);
            Assert.Equal(string.Join(Environment.NewLine, @"exe: C:\tools\x.exe", "argv[0]: -a", "argv[1]: b c"),
                runtime.ArgumentListEvidence);

            var expected = ReportReviewViewModel.FromJson(
                json, source, artifact, language, reopen ? null : result.InspectionSnapshot, token);
            DeliveredReportComparison.AssertEqual(
                JsonSerializer.SerializeToNode(expected), JsonSerializer.SerializeToNode(report), "Relocalized");
        }
    }

    private static CompositionRunResult CreateRichReportResult()
    {
        byte[] before = new byte[256];
        byte[] after = new byte[256];
        after[40] = 1;
        string beforeHash = Convert.ToHexStringLower(SHA256.HashData(before.AsSpan(40, 1)));
        string afterHash = Convert.ToHexStringLower(SHA256.HashData(after.AsSpan(40, 1)));
        var report = new CompositionRunReport(
            "rich-run", "profile", "1.0.0", "NT51929", "general-replace", "general-replace", CompositionKind.Replace,
            new DateTimeOffset(2026, 9, 6, 1, 2, 3, 450, TimeSpan.FromHours(8)), DateTimeOffset.UnixEpoch,
            [
                new InputArtifactSummary("reference-image", "base.bin", 256, beforeHash),
                new InputArtifactSummary("dp-input", "dp.bin", 1, afterHash),
            ],
            [
                new OperationRunSummary("copy-a", 1, CompositionOperationKind.CopyRange, OperationRunStatus.Succeeded,
                    "dp-input", new ByteRange(0, 16), "output-image", new ByteRange(0x100, 16), OverlapPolicy.Reject,
                    null, null, [], [], "Copy DP. Combiner command: tool.exe -a.",
                    OperationProvenance.SavedRule("rule", "1.0")),
                new OperationRunSummary("post", 2, CompositionOperationKind.RunExternalProcessor,
                    OperationRunStatus.Failed, null, null, "output-image", new ByteRange(0, 0x100),
                    OverlapPolicy.Reject, "proc", "tool", [new ByteRange(0, 4)],
                    [new ByteRange(8, 4), new ByteRange(16, 2)], "Refresh", null,
                    [new ExternalProcessInvocation(@"C:\tools\x.exe", @"C:\work", ["-a", "b c"])]),
            ],
            [
                new MutationRunSummary("copy-a", CompositionOperationKind.CopyRange, "output-image",
                    new ByteRange(40, 1), 1, beforeHash, afterHash, "Copied"),
            ],
            [
                new CompositionIssue("TP_UNIFORM_CONTENT_WARNING", "Identical original", "same-rule", "warning"),
                new CompositionIssue(CompositionIssueCodes.InputAddressSpaceTruncated, "cut", null, "warning"),
                new CompositionIssue(CompositionIssueCodes.InputAddressSpaceLengthMismatch, "length", "copy-a"),
            ],
            new OutputArtifactSummary("out.bin", 256, Convert.ToHexStringLower(SHA256.HashData(after)), committed: true),
            [
                new OutputDifferenceSummary("d1", new ByteRange(40, 1), 1,
                    OutputDifferenceClassifications.DeclaredReplacement, true, "ev1", "because", "",
                    beforeHash, afterHash, "00", "01", 1, true,
                    new OutputDifferenceSemantic("cat", "Category", "subject", "Subject", "Semantic why"),
                    OutputDifferenceReplaySegment.CreateWithAlignedContext(before, after, new ByteRange(40, 1))),
                new OutputDifferenceSummary("d2", new ByteRange(48, 4), 2,
                    OutputDifferenceClassifications.PostbuildCrcHeader, true, "ev2", "postbuild", "Header",
                    "1111111111111111111111", "2222222222222222222222",
                    semantic: new OutputDifferenceSemantic(
                        "cat", "Category", "subject-2", "Subject 2", "why 2", "parent", "Parent")),
                new OutputDifferenceSummary("d3", new ByteRange(64, 4), 4, OutputDifferenceClassifications.Unexpected,
                    true, "ev3", "surprise", "Gap", "3333", "4444", "AABB", "CCDD", 2, false),
            ],
            inputDiagnostics:
            [
                new InputDiagnosticSummary(1, "tp-input",
                    new InputDiagnosticEvidence("tp-input", null, null, new ByteRange(0x7000, 0x39000), 0xFF)),
                new InputDiagnosticSummary(2, "tp-input",
                    new InputDiagnosticEvidence("tp-input", 262143, 262144, new ByteRange(0x7000, 0x39000), null)),
            ]);
        return new CompositionRunResult(
            CompositionExecutionStatus.Succeeded, after, report, null, "output-image", "reference-image", before, after);
    }

    private static string ToReportLineSignature(ReportLineViewModel line)
    {
        return JsonSerializer.Serialize(new
        {
            line.Title,
            line.Detail,
            line.Meta,
            line.CodeBlock,
            line.CodeBlockLabel,
            line.OperationKind,
            line.OperationTarget,
            line.OperationStatus,
            line.Severity,
            line.Classification,
            line.IsAccepted,
            line.Range,
            line.ChangedSummary,
            line.Reason,
            line.SectionLabel,
            line.InputRole,
            line.InputSizeLabel,
            line.InputAddressSpace,
            Badges = line.Badges.Select(static badge => badge.Text),
            Facts = line.Facts.Select(static fact => new { fact.Label, fact.Value, fact.IsTechnical }),
            Ranges = line.RangeRows.Select(static row => new { row.Kind, row.AddressSpace, row.Range, row.Source }),
            Commands = line.RuntimeCommands.Select(static command => new
            {
                command.Title,
                command.ArgumentListEvidence,
                command.WorkingDirectoryDetail,
            }),
        });
    }

    /// <summary>Large reports retain complete evidence while deferring unexpanded difference row models.</summary>
    [Fact]
    public async Task LargeChangeReportUsesBoundedPagesAndKeepsCompleteJson()
    {
        const int differenceCount = 1_000;
        const int sectionCount = 40;
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(differenceCount, sectionCount);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        _ = await LoadReportAsync(
            viewModel,
            json,
            "large-report.json",
            TestContext.Current.CancellationToken);

        Assert.Equal(json, viewModel.Reports.LoadedReportJson);
        Assert.Equal(differenceCount, viewModel.Reports.LoadedReport.OutputDifferenceCount);
        Assert.Equal(differenceCount, viewModel.Reports.LoadedReport.OutputDifferences.Count);
        Assert.Equal(0, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
        Assert.Equal(sectionCount, viewModel.Reports.LoadedReport.OutputDifferenceGroups.Count);
        string[] expectedSectionOrder =
        [
            .. Enumerable.Range(0, sectionCount).Select(index => $"Section {index:D2}"),
        ];
        Assert.Equal(expectedSectionOrder, viewModel.Reports.LoadedReport.OutputDifferenceGroups.Select(group => group.Title));
        Assert.Equal(expectedSectionOrder, viewModel.Reports.LoadedReport.OutputDifferenceSummaryRows.Select(row => row.Label));
        Assert.False(viewModel.Reports.LoadedReport.OutputDifferenceGroups[0].IsReviewRequired);
        Assert.True(viewModel.Reports.LoadedReport.OutputDifferenceGroups[^1].IsReviewRequired);
        Assert.Equal("expected", viewModel.Reports.LoadedReport.OutputDifferenceSummaryRows[0].Status);
        Assert.Equal("review", viewModel.Reports.LoadedReport.OutputDifferenceSummaryRows[^1].Status);
        Assert.Equal(8, viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.VisibleCount);
        Assert.Equal(8, viewModel.Reports.LoadedReport.OutputDifferenceSummaryPage.VisibleCount);
        Assert.True(viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.HasMoreItems);

        ReportDifferenceGroupViewModel firstGroup = Assert.IsType<ReportDifferenceGroupViewModel>(
            viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.Items[0]);
        Assert.Equal("Section 00", firstGroup.Title);
        Assert.False(firstGroup.IsReviewRequired);
        Assert.False(firstGroup.IsExpanded);
        Assert.Equal(25, firstGroup.RowsPage.TotalCount);
        Assert.Equal(0, firstGroup.RowsPage.VisibleCount);
        Assert.Equal(0, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
        firstGroup.IsExpanded = true;
        Assert.Equal(24, firstGroup.RowsPage.VisibleCount);
        Assert.Equal(24, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
        ReportLineViewModel firstDifference = Assert.IsType<ReportLineViewModel>(firstGroup.RowsPage.Items[0]);
        Assert.Equal("diff-00000", firstDifference.Title);
        Assert.Same(firstDifference, firstGroup.Rows[0]);
        Assert.Same(firstDifference, viewModel.Reports.LoadedReport.OutputDifferences[0]);
        Assert.Equal(24, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
        firstGroup.IsExpanded = false;
        firstGroup.IsExpanded = true;
        Assert.Equal(24, firstGroup.RowsPage.VisibleCount);
        Assert.Equal(24, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
        Assert.True(firstGroup.RowsPage.LoadMoreCommand.CanExecute(null));
        firstGroup.RowsPage.LoadMoreCommand.Execute(null);
        Assert.Equal(25, firstGroup.RowsPage.VisibleCount);
        Assert.Equal(25, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
        Assert.False(firstGroup.RowsPage.HasMoreItems);
        Assert.False(firstGroup.RowsPage.LoadMoreCommand.CanExecute(null));
        Assert.Equal("Showing 25/25", firstGroup.RowsPage.PageStatus);
        Assert.Equal("All items loaded", firstGroup.RowsPage.LoadMoreLabel);

        viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.LoadMoreCommand.Execute(null);
        Assert.Equal(16, viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.VisibleCount);
        Assert.Equal(differenceCount, viewModel.Reports.LoadedReport.OutputDifferenceCount);
        Assert.Equal(25, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
    }

    /// <summary>Legacy full-hex evidence remains complete in the raw report JSON.</summary>
    [Fact]
    public void LargeChangeReportKeepsCompleteLegacyFullHexJson()
    {
        string json = ReportJsonSamples.ReplaceWithFullHexOutputDifference(byteCount: 4_096);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(json, "legacy-full-hex.json");

        Assert.Equal(json, viewModel.Reports.LoadedReportJson);
        Assert.Contains(new string('A', 512), viewModel.Reports.LoadedReportJson, StringComparison.Ordinal);
    }

    /// <summary>Lazy byte slices preserve escaped labels after the summary parser releases its JSON document.</summary>
    [Fact]
    public void LazyDifferenceSlicePreservesEscapedSectionText()
    {
        const string sectionPrefix = "觸控 / \"CRC\" 欄位";
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(
            count: 8,
            sectionCount: 4,
            sectionPrefix);

        var report = ReportReviewViewModel.FromJson(json, "escaped-section.json", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, report.MaterializedOutputDifferenceCount);
        ReportDifferenceGroupViewModel firstGroup = report.OutputDifferenceGroups[0];
        Assert.Equal($"{sectionPrefix} 00", firstGroup.Title);
        firstGroup.IsExpanded = true;
        ReportLineViewModel firstRow = Assert.IsType<ReportLineViewModel>(firstGroup.RowsPage.Items[0]);
        Assert.Equal($"{sectionPrefix} 00", firstRow.SectionLabel);
        Assert.Same(firstRow, report.OutputDifferences[0]);
    }

    /// <summary>The wire index follows root-property semantics and keeps complete nested array entries.</summary>
    [Fact]
    public void DifferenceSliceIndexUsesLastTopLevelPropertyAndExactEntryBounds()
    {
        const string firstEntry = /*lang=json,strict*/ "{\"DifferenceId\":\"first\",\"Classification\":\"DeclaredReplacement\",\"IsAccepted\":true,\"SectionLabel\":\"First\"}";
        const string lastEntryOne = /*lang=json,strict*/ "{\"DifferenceId\":\"last-1\",\"Classification\":\"DeclaredReplacement\",\"IsAccepted\":true,\"SectionLabel\":\"最後🚀\",\"Nested\":{\"Values\":[1,{\"Value\":2}]}}";
        const string lastEntryTwo = /*lang=json,strict*/ "{\"DifferenceId\":\"last-2\",\"Classification\":\"Unexpected\",\"IsAccepted\":false,\"SectionLabel\":\"審查😀\",\"Nested\":[{\"Values\":[3,4]},5]}";
        string json = $$"""
            {
              "Title": "前置🧭",
              "Container": { "OutputDifferences": [{{firstEntry}}] },
              "OutputDifferences": [{{firstEntry}}],
              "OutputDifferences": [{{lastEntryOne}},{{lastEntryTwo}}]
            }
            """;
        byte[] utf8 = Encoding.UTF8.GetBytes(json);

        ReportReviewViewModel.JsonValueSlice[] slices =
            ReportReviewViewModel.IndexOutputDifferences(utf8, CancellationToken.None);
        var report = ReportReviewViewModel.FromJson(json, "wire-contract.json", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, slices.Length);
        Assert.Equal(lastEntryOne, Encoding.UTF8.GetString(utf8, slices[0].Start, slices[0].Length));
        Assert.Equal(lastEntryTwo, Encoding.UTF8.GetString(utf8, slices[1].Start, slices[1].Length));
        Assert.True(json.AsSpan(slices[0].CharStart, slices[0].CharLength).SequenceEqual(lastEntryOne));
        Assert.True(json.AsSpan(slices[1].CharStart, slices[1].CharLength).SequenceEqual(lastEntryTwo));
        Assert.Equal(["last-1", "last-2"], report.OutputDifferences.Select(row => row.Title));
        Assert.Equal(["最後🚀", "審查😀"], report.OutputDifferenceGroups.Select(group => group.Title));
    }

    /// <summary>Malformed UTF-16 is rejected before a lazy difference model can be published.</summary>
    [Fact]
    public void DifferenceProjectionRejectsUnpairedUtf16BeforeLazyPublication()
    {
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 1, sectionCount: 1);
        string malformed = json.Replace("Section", "Section\uD800", StringComparison.Ordinal);

        _ = Assert.Throws<EncoderFallbackException>(() =>
            ReportReviewViewModel.FromJson(malformed, "unpaired-surrogate.json", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A compound value cannot bypass cancellation after its opening token was consumed.</summary>
    [Fact]
    public void DifferenceSliceCompoundValueSkipObservesCancellationAfterEntry()
    {
        _ = Assert.ThrowsAny<OperationCanceledException>(SkipEnteredCompoundValueWithCancellation);
    }

    private static void SkipEnteredCompoundValueWithCancellation()
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(/*lang=json,strict*/ "{\"Nested\":[{\"Values\":[0,1,2]}]}");
        var reader = new Utf8JsonReader(utf8);
        Assert.True(reader.Read());
        Assert.Equal(JsonTokenType.StartObject, reader.TokenType);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        ReportReviewViewModel.SkipJsonValue(ref reader, cancellationSource.Token);
    }

    /// <summary>Cancelled background projection does not publish a partial report or history entry.</summary>
    [Fact]
    public async Task CancelledChangeReportProjectionPublishesNoPartialState()
    {
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 1_000, sectionCount: 40);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            LoadReportAsync(viewModel, json, "cancelled-report.json", cancellationSource.Token));

        Assert.False(viewModel.Reports.HasLoadedReport);
        Assert.False(viewModel.Reports.HasReportHistory);
        Assert.Equal(string.Empty, viewModel.Reports.LoadedReportJson);
    }

    /// <summary>A cancelled run projection cannot publish its verified in-session Hex Diff snapshot.</summary>
    [Fact]
    public async Task CancelledRunHexDiffProjectionPublishesNoPartialState()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            viewModel.RunSession.ProjectAndApplyRunResultAsync(viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode), result, build: false, cancellationSource.Token));

        Assert.False(viewModel.Reports.HasLoadedReport);
        Assert.False(viewModel.Reports.HasReportHistory);
        Assert.Equal(string.Empty, viewModel.Reports.LoadedReportJson);
    }

    /// <summary>A language change during background projection cannot publish a stale-language report.</summary>
    [Fact]
    public async Task ChangeReportProjectionReplaysWhenLanguageChangesInFlight()
    {
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 2_000, sectionCount: 40);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Task loading = LoadReportAsync(
            viewModel,
            json,
            "language-race-report.json",
            TestContext.Current.CancellationToken);
        viewModel.SelectedLanguage = "Traditional Chinese";
        await loading;

        Assert.Equal(ShellLanguage.ChineseTraditional, viewModel.Text.Language);
        ReportLineViewModel firstDifference = viewModel.Reports.LoadedReport.OutputDifferences[0];
        Assert.Contains(firstDifference.Badges, badge => badge.Text == "預期");
        Assert.Equal("已顯示 8/40 筆", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.PageStatus);
        Assert.Equal("再載入 8 筆（尚餘 32 筆）", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.LoadMoreLabel);
        for (int index = 0; index < 4; index++)
        {
            viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.LoadMoreCommand.Execute(null);
        }

        Assert.Equal("已顯示 40/40 筆", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.PageStatus);
        Assert.Equal("已載入全部項目", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.LoadMoreLabel);
        Assert.Equal(json, viewModel.Reports.LoadedReportJson);
    }

    /// <summary>A slower earlier load cannot overwrite a newer report or append stale history.</summary>
    [Fact]
    public async Task ChangeReportProjectionUsesLatestLoadGeneration()
    {
        string olderJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 10_000, sectionCount: 40);
        string newerJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "newer-report");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Task olderLoad = LoadReportAsync(
            viewModel,
            olderJson,
            "older-large-report.json",
            TestContext.Current.CancellationToken);
        viewModel.Reports.LoadReportJson(newerJson, "newer-report.json");
        await olderLoad;

        Assert.Equal("newer-report.json", viewModel.Reports.LoadedReport.SourceName);
        Assert.Equal(newerJson, viewModel.Reports.LoadedReportJson);
        ReportHistoryEntryViewModel historyEntry = Assert.Single(viewModel.Reports.ReportHistoryEntries);
        Assert.Equal("newer-report.json", historyEntry.SourceName);
    }

    /// <summary>A stale run projection cannot publish a verified Hex Diff or append report history.</summary>
    [Fact]
    public async Task RunHexDiffProjectionUsesLatestReportGeneration()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        using var source = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        string runId = source.RootElement.GetProperty("RunId").GetString()!;
        CompositionRunResult largeResult = WithReport(
            result,
            CreateLargeDifferenceReport(
                result.Report,
                count: 10_000,
                sectionCount: 40,
                runId: runId));
        string newerJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "newer-report");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Task olderProjection = viewModel.RunSession.ProjectAndApplyRunResultAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            largeResult,
            build: false,
            TestContext.Current.CancellationToken);
        viewModel.Reports.LoadReportJson(newerJson, "newer-report.json");
        await olderProjection;

        Assert.Equal("newer-report.json", viewModel.Reports.LoadedReport.SourceName);
        Assert.Equal(newerJson, viewModel.Reports.LoadedReportJson);
        Assert.True(viewModel.Reports.LoadedReport.HexDiff.HasDifferenceWorkspace);
        Assert.False(viewModel.Reports.LoadedReport.HexDiff.IsReportedRangeMode);
        Assert.True(viewModel.Reports.LoadedReport.HexDiff.HasNoViewportBytes);
        ReportHistoryEntryViewModel historyEntry = Assert.Single(viewModel.Reports.ReportHistoryEntries);
        Assert.Equal("newer-report.json", historyEntry.SourceName);
    }

    /// <summary>Reopening the same saved run retains its projected rows and original JSON.</summary>
    [Fact]
    public async Task ReopeningSameSavedReportReusesLoadedReview()
    {
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 5_000, sectionCount: 40);
        ReportPresentationViewModel reports = PresentationTestHost.CreateViewModel().Reports;
        reports.LoadReportJson(json, "saved.json");
        ReportHistoryEntryViewModel entry = Assert.Single(reports.ReportHistoryEntries);
        reports.LoadReportJson(ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "latest"), "latest.json");

        await reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(entry);
        ReportReviewViewModel first = reports.LoadedReport;
        Assert.Equal(5_000, first.OutputDifferenceCount);
        ReportLineViewModel difference = first.OutputDifferences[0];
        reports.CloseReportCommand.Execute(null);
        Assert.False(reports.IsReportModalOpen);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Task reopen = reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(entry);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(reopen.IsCompletedSuccessfully);
        await reopen;

        Assert.True(allocated < json.Length, $"Reopening the review allocated {allocated} bytes.");
        Assert.True(reports.IsReportModalOpen);
        Assert.True(reports.IsReportReviewViewOpen);
        Assert.Same(first, reports.LoadedReport);
        Assert.Same(difference, reports.LoadedReport.OutputDifferences[0]);
        Assert.Equal(json, reports.LoadedReportJson);
        Assert.Equal(2, reports.ReportHistoryCount);
    }

    /// <summary>A large history reopen cannot overwrite a newer report and never records another run.</summary>
    [Fact]
    public async Task ChangeReportHistoryReopenUsesLatestProjectionGeneration()
    {
        string olderJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 10_000, sectionCount: 40);
        string currentJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "current-report");
        string newerJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "newer-after-history");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.Reports.LoadReportJson(olderJson, "older-history-report.json");
        ReportHistoryEntryViewModel olderEntry = viewModel.Reports.ReportHistoryEntries[0];
        viewModel.Reports.LoadReportJson(currentJson, "current-report.json");

        Task reopening = viewModel.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(olderEntry);
        viewModel.Reports.LoadReportJson(newerJson, "newer-after-history.json");
        await reopening;

        Assert.Equal("newer-after-history.json", viewModel.Reports.LoadedReport.SourceName);
        Assert.Equal(newerJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal(3, viewModel.Reports.ReportHistoryCount);
        Assert.Equal("newer-after-history.json", viewModel.Reports.ReportHistoryEntries[0].SourceName);
    }

    /// <summary>Explicit history navigation and cleanup choices cancel an in-flight reopen.</summary>
    [Theory]
    [InlineData("cancel")]
    [InlineData("close")]
    [InlineData("back")]
    [InlineData("clear-cancel")]
    [InlineData("clear-confirm")]
    [InlineData("remove")]
    public async Task ChangeReportHistoryReopenHonorsInFlightUserAction(string action)
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            string olderJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 5_000, sectionCount: 40);
            string currentJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "current-before-action");
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            viewModel.Reports.LoadReportJson(olderJson, "older-action-report.json");
            ReportHistoryEntryViewModel olderEntry = viewModel.Reports.ReportHistoryEntries[0];
            viewModel.Reports.LoadReportJson(currentJson, "current-before-action.json");
            viewModel.Reports.ShowReportHistoryCommand.Execute(null);
            IReadOnlyList<ReportHistorySnapshot> history = viewModel.Reports.ExportReportHistory();
            ReportReviewViewModel currentReport = viewModel.Reports.LoadedReport;

            int canExecuteNotifications = 0;
            IAsyncRelayCommand<ReportHistoryEntryViewModel> command = viewModel.Reports.OpenReportHistoryEntryAsyncCommand;
            command.CanExecuteChanged += (_, _) => canExecuteNotifications++;
            command.Execute(olderEntry);
            Task reopening = Assert.IsType<Task>(command.ExecutionTask, exactMatch: false);
            Assert.True(command.IsRunning);
            Assert.False(command.CanExecute(olderEntry));
            Assert.True(canExecuteNotifications > 0);
            switch (action)
            {
                case "cancel":
                    command.Cancel();
                    break;
                case "close":
                    viewModel.Reports.CloseReportCommand.Execute(null);
                    break;
                case "back":
                    viewModel.Reports.CloseReportHistoryCommand.Execute(null);
                    break;
                case "clear-cancel":
                case "clear-confirm":
                    viewModel.Reports.ClearReportHistoryCommand.Execute(null);
                    Assert.True(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
                    Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
                    await reopening;
                    Assert.Same(currentReport, viewModel.Reports.LoadedReport);
                    Assert.Equal(currentJson, viewModel.Reports.LoadedReportJson);
                    Assert.Equal(history, viewModel.Reports.ExportReportHistory());
                    Assert.True(viewModel.Reports.IsReportHistoryViewOpen);
                    Assert.True(viewModel.Reports.IsReportModalOpen);
                    Assert.True(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
                    Assert.True(viewModel.Reports.IsClearAllHistoryDeletionPending);
                    Assert.Null(viewModel.Reports.PendingHistoryDeletion);
                    if (action == "clear-confirm")
                    {
                        viewModel.Reports.ConfirmReportHistoryDeletionCommand.Execute(null);
                    }
                    else
                    {
                        viewModel.Reports.CancelReportHistoryDeletionCommand.Execute(null);
                    }
                    Assert.False(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
                    break;
                case "remove":
                    viewModel.Reports.RemoveReportHistoryEntryCommand.Execute(olderEntry);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown test action '{action}'.");
            }

            await reopening;

            Assert.False(command.IsRunning);
            Assert.True(command.CanExecute(olderEntry));
            Assert.True(canExecuteNotifications >= 2);
            Assert.Equal("current-before-action.json", viewModel.Reports.LoadedReport.SourceName);
            Assert.Equal(currentJson, viewModel.Reports.LoadedReportJson);
            Assert.False(viewModel.Reports.HasReportToast);
            if (action == "close")
            {
                Assert.False(viewModel.Reports.IsReportModalOpen);
            }
            else if (action == "back")
            {
                Assert.True(viewModel.Reports.IsReportModalOpen);
                Assert.False(viewModel.Reports.IsReportHistoryViewOpen);
            }
            else if (action == "clear-confirm")
            {
                Assert.Empty(viewModel.Reports.ReportHistoryEntries);
            }
            else if (action == "clear-cancel")
            {
                Assert.Equal(history, viewModel.Reports.ExportReportHistory());
                Assert.True(viewModel.Reports.IsReportHistoryViewOpen);
            }
            else if (action == "remove")
            {
                Assert.DoesNotContain(olderEntry, viewModel.Reports.ReportHistoryEntries);
            }
        });
    }

    /// <summary>A language change during history projection publishes only the stable language.</summary>
    [Fact]
    public async Task ChangeReportHistoryReopenReplaysLanguageDrift()
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            string olderJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 5_000, sectionCount: 40);
            string currentJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "current-language");
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            viewModel.Reports.LoadReportJson(olderJson, "older-language-report.json");
            ReportHistoryEntryViewModel olderEntry = viewModel.Reports.ReportHistoryEntries[0];
            viewModel.Reports.LoadReportJson(currentJson, "current-language-report.json");

            Task reopening = viewModel.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(olderEntry);
            Assert.True(viewModel.Reports.OpenReportHistoryEntryAsyncCommand.IsRunning);
            viewModel.SelectedLanguage = "Traditional Chinese";
            await reopening;

            Assert.Equal("older-language-report.json", viewModel.Reports.LoadedReport.SourceName);
            Assert.Contains(viewModel.Reports.LoadedReport.OutputDifferences[0].Badges, badge => badge.Text == "預期");
            Assert.Equal("已顯示 8/40 筆", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.PageStatus);
            Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
        });
    }

    /// <summary>Language selection returns before a large report is atomically relocalized.</summary>
    [Fact]
    public async Task ChangeReportRelocalizationRunsOffDispatcherAndPublishesAtomically()
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 5_000, sectionCount: 40);
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            viewModel.Reports.LoadReportJson(json, "large-language-report.json");

            viewModel.SelectedLanguage = "Traditional Chinese";
            Task relocalization = Assert.IsType<Task>(viewModel.Reports.RelocalizationTask, exactMatch: false);

            Assert.True(viewModel.Reports.IsRelocalizationRunning);
            Assert.Contains(viewModel.Reports.LoadedReport.OutputDifferences[0].Badges, badge => badge.Text == "expected");
            await relocalization;

            Assert.False(viewModel.Reports.IsRelocalizationRunning);
            Assert.Equal(5_000, viewModel.Reports.LoadedReport.OutputDifferenceCount);
            Assert.Equal(0, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
            Assert.Equal(1, viewModel.Reports.LoadedReport.HexDiff.MaterializedRangeCount);
            Assert.Contains(viewModel.Reports.LoadedReport.OutputDifferences[0].Badges, badge => badge.Text == "預期");
            Assert.Equal(1, viewModel.Reports.LoadedReport.MaterializedOutputDifferenceCount);
            Assert.Equal("已顯示 8/40 筆", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.PageStatus);
            Assert.Equal(json, viewModel.Reports.LoadedReportJson);
            Assert.Equal(1, viewModel.Reports.ReportHistoryCount);
        });
    }

    /// <summary>A newer report cancels relocalization and remains the only published review.</summary>
    [Fact]
    public async Task ChangeReportRelocalizationCannotOverwriteNewerReport()
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            string olderJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 5_000, sectionCount: 40);
            string newerJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "newer-language-report");
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            viewModel.Reports.LoadReportJson(olderJson, "older-language-report.json");

            viewModel.SelectedLanguage = "Traditional Chinese";
            Task relocalization = Assert.IsType<Task>(viewModel.Reports.RelocalizationTask, exactMatch: false);
            Assert.True(viewModel.Reports.IsRelocalizationRunning);
            viewModel.Reports.LoadReportJson(newerJson, "newer-language-report.json");
            Assert.True(viewModel.Reports.IsRelocalizationRunning);
            viewModel.SelectedLanguage = "English";
            await relocalization;

            Assert.Equal("newer-language-report.json", viewModel.Reports.LoadedReport.SourceName);
            Assert.Equal(newerJson, viewModel.Reports.LoadedReportJson);
            Assert.Contains(viewModel.Reports.LoadedReport.OutputDifferences[0].Badges, badge => badge.Text == "expected");
            Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
        });
    }

    /// <summary>Rapid language requests coalesce into one cancellable command execution.</summary>
    [Fact]
    public async Task ChangeReportRelocalizationCoalescesRapidLanguageRequests()
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 5_000, sectionCount: 40);
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            viewModel.Reports.LoadReportJson(json, "rapid-language-report.json");

            viewModel.SelectedLanguage = "Traditional Chinese";
            Task firstRequest = Assert.IsType<Task>(viewModel.Reports.RelocalizationTask, exactMatch: false);
            Assert.True(viewModel.Reports.IsRelocalizationRunning);
            viewModel.SelectedLanguage = "English";
            Task latestRequest = Assert.IsType<Task>(viewModel.Reports.RelocalizationTask, exactMatch: false);

            Assert.Same(firstRequest, latestRequest);
            await latestRequest;

            Assert.False(viewModel.Reports.IsRelocalizationRunning);
            Assert.Contains(viewModel.Reports.LoadedReport.OutputDifferences[0].Badges, badge => badge.Text == "expected");
            Assert.Equal("Showing 8/40", viewModel.Reports.LoadedReport.OutputDifferenceGroupPage.PageStatus);
            Assert.Equal(json, viewModel.Reports.LoadedReportJson);
            Assert.Equal(1, viewModel.Reports.ReportHistoryCount);
        });
    }

    /// <summary>Relocalizing an existing report does not cancel a newer in-flight load.</summary>
    [Fact]
    public async Task LanguageChangeKeepsNewerInFlightReportGeneration()
    {
        string oldJson = ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(runId: "old-report");
        string newJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 10_000, sectionCount: 40);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.Reports.LoadReportJson(oldJson, "old-report.json");

        Task newLoad = LoadReportAsync(
            viewModel,
            newJson,
            "new-large-report.json",
            TestContext.Current.CancellationToken);
        viewModel.SelectedLanguage = "Traditional Chinese";
        await newLoad;

        Assert.Equal("new-large-report.json", viewModel.Reports.LoadedReport.SourceName);
        Assert.Equal(newJson, viewModel.Reports.LoadedReportJson);
        Assert.Contains(viewModel.Reports.LoadedReport.OutputDifferences[0].Badges, badge => badge.Text == "預期");
        Assert.Equal("new-large-report.json", viewModel.Reports.ReportHistoryEntries[0].SourceName);
    }

    private static async Task<bool> LoadReportAsync(
        MainWindowViewModel viewModel,
        string json,
        string sourceName,
        CancellationToken cancellationToken)
    {
        ReportPublicationResult result = await viewModel.Reports.LoadReportFileAsync(
            _ => ValueTask.FromResult(json),
            sourceName,
            cancellationToken);
        return result.Outcome == ReportPublicationOutcome.Published;
    }
}
