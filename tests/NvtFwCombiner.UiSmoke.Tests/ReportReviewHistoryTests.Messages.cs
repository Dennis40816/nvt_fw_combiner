using System.Text.Json.Nodes;
using NvtFwCombiner.Contracts.Reports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReportReviewHistoryTests
{
    /// <summary>Load, save, copy and history notices retain names while hiding original diagnostics.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReportNoticesUseLocalizedNamesAndRecovery(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var text = ShellTextResources.For(language);
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        reports.LoadReportJson("invalid json", "broken.json");
        Assert.Equal(text.Get("ReportLoadError"), reports.LoadedReport.PrimaryIssue.IssueSummary);
        Assert.Equal(text.Format("ReportReadHint", "broken.json"), reports.LoadedReport.NextStepDetail);
        Assert.NotEmpty(reports.LoadedReport.PrimaryIssue.CodeBlock);
        reports.LoadReportError("unreadable.json", "raw failure");
        Assert.Equal(text.Get("ReportLoadFailedStatus"), reports.LoadedReport.PrimaryIssue.IssueSummary);
        Assert.Equal(text.Format("ReportLoadHint", "unreadable.json"), reports.LoadedReport.NextStepDetail);
        Assert.Equal(text.Format("ReportIssueToast", "unreadable.json"), reports.ReportToastText);

        _ = await reports.LoadReportFileAsync(_ => ValueTask.FromResult("invalid json"),
            "selected.json", TestContext.Current.CancellationToken);
        Assert.Equal(text.Format("ReportLoadFailedSourceToast", "selected.json"), reports.ReportLoadFailureText);
        Assert.Equal(reports.ReportLoadFailureText, reports.ReportToastText);
        Assert.NotEmpty(reports.ReportLoadFailureReason!);
        reports.NotifyReportLoadFailed("picker failure");
        Assert.Equal(text.Get("ReportLoadFailedToast"), reports.ReportToastText);
        string[] headlineKeys = ["ReportLoadFailedToast", "ReportLoadFailedSourceToast", "ReportIssueToast",
            "ReportSaveFailedToast", "ReportSaveFailedDestinationToast", "ReportSavedWithCleanupWarning",
            "ReportCopyFailedTitle", "ReportHistoryStorageWarning", "ReportHistoryOpenFailed",
            "ReportHexDiffMissingReplay", "ReportHexDiffInvalidRange", "ReportHexDiffSessionMismatch"];
        Assert.All(headlineKeys, key =>
        {
            string headline = text.Get(key).Split('\n')[0];
            Assert.True(headline.EndsWith('.') || headline.EndsWith('。'), headline);
        });
        reports.NotifyReportSaveFailed("destination.json");
        Assert.Equal(text.Format("ReportSaveFailedDestinationToast", "destination.json"), reports.ReportToastText);
        Assert.DoesNotContain("raw save failure", reports.ReportToastText, StringComparison.Ordinal);
        reports.NotifyReportSaveFailed("destination.json", new IOException("raw save failure"));
        Assert.DoesNotContain("raw save failure", reports.ReportToastText, StringComparison.Ordinal);
        Assert.Equal("raw save failure", reports.ReportToast.Diagnostic);
        reports.NotifyReportSaveFailed();
        Assert.Equal(text.Get("ReportSaveFailedToast"), reports.ReportToastText);
        reports.NotifyReportSaved("destination.json", bestEffortProviderWrite: true);
        Assert.Equal(text.Format("ReportSavedWithCleanupWarning", "destination.json"), reports.ReportToastText);
        reports.SetShellToast(text.ReportCopyFailedTitle, text.ReportCopyFailedDetail);
        Assert.Equal(text.Get("ReportCopyFailedTitle"), reports.ShellToastTitle);
        Assert.Equal(text.Get("ReportCopyFailedDetail"), reports.ReportToastText);

        IReadOnlyList<ReportHistorySnapshot> snapshots =
        [new("valid.json", ReportJsonSamples.Succeeded(), string.Empty), new("broken-history.json", "invalid json", string.Empty)];
        _ = await reports.LoadReportHistoryAsync(_ => Task.FromResult(snapshots), TestContext.Current.CancellationToken);
        _ = Assert.Single(reports.ReportHistoryEntries);
        Assert.True(reports.HasReportLoadFailure);
        Assert.Equal(text.Format("ReportHistoryOpenFailed", "broken-history.json"), reports.ReportLoadFailureText);
        Assert.NotEmpty(reports.ReportLoadFailureReason!);
        ReportHistoryMetadataSnapshot metadata = Assert.Single(reports.ExportReportHistory()).Metadata;
        snapshots = [snapshots[0], new("broken-history.json", "invalid json", string.Empty, metadata)];
        _ = await reports.LoadReportHistoryAsync(_ => Task.FromResult(snapshots), TestContext.Current.CancellationToken);
        _ = Assert.Single(reports.ReportHistoryEntries);
        Assert.Equal(text.Format("ReportHistoryOpenFailed", "broken-history.json"), reports.ReportLoadFailureText);
        Assert.NotEmpty(reports.ReportLoadFailureReason!);
        Assert.Equal(text.Format("ReportHistoryStorageWarning", "2 MB", "1 MB"),
            text.GetReportHistoryStorageWarning("2 MB", "1 MB"));
        text = ShellTextResources.For(chinese ? ShellLanguage.English : ShellLanguage.ChineseTraditional);
        reports.ApplyLanguageChanged();
        await (reports.RelocalizationTask ?? Task.CompletedTask);
        Assert.Equal(text.Format("ReportHistoryOpenFailed", "broken-history.json"), reports.ReportLoadFailureText);
        Assert.Equal(reports.ReportLoadFailureText, reports.ReportToastText);
    }

    /// <summary>An unreadable report translates its guidance without replacing the original parser diagnostic.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReportReadFailureRelocalizesWithoutChangingDiagnostic(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        reports.LoadReportJson("invalid json", "broken.json");
        string diagnostic = reports.LoadedReport.PrimaryIssue.CodeBlock;
        text = ShellTextResources.For(chinese ? ShellLanguage.English : ShellLanguage.ChineseTraditional);
        reports.ApplyLanguageChanged();
        await (reports.RelocalizationTask ?? Task.CompletedTask);
        Assert.Equal(text.Get("ReportLoadError"), reports.LoadedReport.Title);
        Assert.Equal(text.Format("ReportReadHint", "broken.json"), reports.LoadedReport.NextStepDetail);
        Assert.Equal(diagnostic, reports.LoadedReport.PrimaryIssue.CodeBlock);
        Assert.Equal("invalid json", reports.LoadedReportJson);
        ReportHistoryEntryViewModel entry = Assert.Single(reports.ReportHistoryEntries);
        Assert.Equal(text.Get("ReportLoadError"), entry.Status);
        Assert.Equal(string.Join("\n", text.Get("ReportLoadError"), text.Format("ReportSourceFacts", "broken.json"), text.Get("ReportReadHint")), entry.ResultDetail);
    }

    /// <summary>Review cards choose the approved issue action and use only optional recorded input evidence.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReportReviewMessagesUseContextAndOptionalEvidence(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var text = ShellTextResources.For(language);
        var incomplete = ReportReviewViewModel.FromJson(
            "{}", "old.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(text.Get("ReportOutcomeUnknown"), incomplete.OutcomeTitle);
        Assert.Equal(text.Format("ReportIncompleteOutcome", "old.json"), incomplete.OutcomeDetail);
        Assert.Equal(text.Get("ReportRawHint"), incomplete.NextStepDetail);
        (string Code, string Title, string Hint)[] cases =
        [
            (CompositionIssueCodes.InputAddressSpaceLengthMismatch, "ReportFixInputSize", "ReportFixInputSizeHint"),
            (CompositionIssueCodes.InputAddressSpaceTruncated, "ReportTruncatedTitle", "ReportTruncatedHint"),
            (CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported, "ReportCheckIcAndRoles", "ReportCheckIcAndRolesHint"),
            (CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown, "ReportCheckBase", "ReportCheckBaseHint"),
            (CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported, "ReportCheckBase", "ReportCheckBaseHint"),
            (CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput, "ReportSelectCtrlRam", "ReportSelectCtrlRamHint"),
            ("unrecognized-issue", "ReportStartWithIssue", "ReportFixIssueHint"),
        ];
        foreach ((string code, string title, string hint) in cases)
        {
            string severity = code == CompositionIssueCodes.InputAddressSpaceTruncated ? "warning" : "error";
            string json = ReportJsonSamples.CtrlRamWarning(issueCode: code, severity: severity, message: "raw diagnostic", operationId: "step");
            var report = ReportReviewViewModel.FromJson(
                json, "run.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(text.Get(title), report.NextStepTitle);
            string expected = text.Get(hint);
            Assert.Equal(expected, report.NextStepDetail);
            if (hint is "ReportCheckIcAndRolesHint" or "ReportCheckBaseHint" or "ReportSelectCtrlRamHint")
            {
                Assert.Equal(chinese ? "IC：NT51927" : "IC: NT51927", report.OutcomeDetail);
                Assert.Contains(report.ProfileId, report.PrimaryIssue.CodeBlock, StringComparison.Ordinal);
                Assert.Contains(report.ModeId, report.PrimaryIssue.CodeBlock, StringComparison.Ordinal);
                if (hint == "ReportCheckBaseHint")
                {
                    JsonNode withBase = JsonNode.Parse(json)!;
                    withBase["Inputs"] = new JsonArray(new JsonObject
                    {
                        ["AddressSpaceId"] = CompositionAddressSpaceIds.ReferenceBase,
                        ["OriginalFileName"] = "base.bin",
                    });
                    ReportReviewViewModel named = ReportReviewViewModel.FromJson(
                        withBase.ToJsonString(), "run.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(text.Format("MergeIssueFileFacts", "Base", "base.bin") + " · " + report.OutcomeDetail, named.OutcomeDetail);
                }
            }
            if (severity == "warning")
            {
                Assert.Equal(text.FormatInvariant("ReportReviewWarningHint", 1, "run.json"), report.OutcomeDetail);
            }
            if (code is CompositionIssueCodes.InputAddressSpaceLengthMismatch or CompositionIssueCodes.InputAddressSpaceTruncated)
            {
                JsonNode root = JsonNode.Parse(json)!;
                root["Inputs"] = new JsonArray(new JsonObject
                {
                    ["AddressSpaceId"] = "ctrlram-input",
                    ["OriginalFileName"] = "clock.bin",
                });
                root["InputDiagnostics"] = new JsonArray(new JsonObject
                {
                    ["IssueIndex"] = 0,
                    ["SlotId"] = "ctrlram-input",
                    ["Evidence"] = new JsonObject
                    {
                        ["AddressSpaceId"] = "ctrlram-input",
                        ["ActualLength"] = 16,
                        ["RequiredEndExclusive"] = 8,
                        ["SourceRange"] = new JsonObject { ["Start"] = 0, ["Length"] = 8, ["EndExclusive"] = 8 },
                    },
                });
                var withEvidence = ReportReviewViewModel.FromJson(
                    root.ToJsonString(), "run.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
                string boundary = text.Format(code == CompositionIssueCodes.InputAddressSpaceTruncated
                    ? "ReportDiagnosticRange" : "ReportDiagnosticEnd", code == CompositionIssueCodes.InputAddressSpaceTruncated ? "[0x0, 0x8)" : "0x8");
                Assert.Equal($"clock.bin · {text.FormatInvariant("ReportDiagnosticRead", 16)} · {boundary}", withEvidence.OutcomeDetail);
                Assert.StartsWith("clock.bin", withEvidence.Issues[0].Detail, StringComparison.Ordinal);
                Assert.DoesNotContain("ctrlram-input", withEvidence.Issues[0].Detail, StringComparison.Ordinal);
                Assert.Equal(expected, withEvidence.NextStepDetail);
                CompositionRunReport typed = ReportInputFeedbackTests.Report(
                    [new CompositionIssue(code, "raw diagnostic", "step", severity)],
                    [new InputDiagnosticSummary(0, "ctrlram-input", new InputDiagnosticEvidence("ctrlram-input", 16, 8, new ByteRange(0, 8), null))],
                    inputs: [new("ctrlram-input", "slot", 16, "abc", "clock.bin")]);
                var live = ReportReviewViewModel.FromReportCancellable(typed, "run.json", null, null, language,
                    TestContext.Current.CancellationToken);
                Assert.Equal(withEvidence.NextStepDetail, live.NextStepDetail);
                Assert.Equal(withEvidence.OutcomeDetail, live.OutcomeDetail);
                Assert.Equal(withEvidence.Issues[0].Detail, live.Issues[0].Detail);
            }
        }
        JsonNode blockedRoot = JsonNode.Parse(ReportJsonSamples.CtrlRamWarning(severity: "error"))!;
        blockedRoot["Output"]!["Size"] = 0;
        var blocked = ReportReviewViewModel.FromJson(
            blockedRoot.ToJsonString(), "run.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(text.Format("ReportNoOutputHint", "run.json"), blocked.OutcomeDetail);
        JsonNode outputRoot = JsonNode.Parse(ReportJsonSamples.CtrlRamWarning(severity: "error"))!;
        outputRoot["Output"]!["Size"] = 8;
        var withOutput = ReportReviewViewModel.FromJson(
            outputRoot.ToJsonString(), "run.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(text.FormatInvariant("ReportReviewIssuesHint", 1, "run.json"), withOutput.OutcomeDetail);
        var warning = ReportReviewViewModel.FromJson(ReportJsonSamples.CtrlRamWarning(issueCode: "other-warning"), "run.json", language: language,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(text.Get("ReportFirstWarningAction"), warning.NextStepDetail);
        ReportLineViewModel unknown = Assert.Single(warning.Issues);
        Assert.Equal(text.Get("ReportUnknownWarning"), unknown.IssueSummary);
        Assert.Equal("run.json" + Environment.NewLine + text.Get("ReportUnknownIssueHint"), unknown.Detail);
        Assert.Contains("other-warning", unknown.CodeBlock, StringComparison.Ordinal);
        Assert.DoesNotContain(unknown.Facts, fact => fact.Label == text.Get("ReportCode"));
    }

    /// <summary>Changes and Hex Diff messages retain bounds, range and rejected snapshot evidence.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReportChangesMessagesUseReportedFacts(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var text = ShellTextResources.For(language);
        foreach (string classification in new[] { OutputDifferenceClassifications.PreservedReference, OutputDifferenceClassifications.Unexpected })
        {
            JsonNode root = JsonNode.Parse(ReportJsonSamples.ReplaceWithManyOutputDifferences(1, 1))!;
            JsonNode difference = root["OutputDifferences"]![0]!;
            difference["Classification"] = classification;
            difference["Explanation"] = null;
            var report = ReportReviewViewModel.FromJson(
                root.ToJsonString(), "changes.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
            ReportLineViewModel row = Assert.Single(report.OutputDifferences);
            Assert.Equal(text.Get("ReportDifferenceReviewRequired"), report.ByteDifferenceTitle);
            Assert.Equal(text.FormatInvariant("ReportDifferenceReviewDetail", 0, 1), report.ByteDifferenceDetail);
            Assert.Equal(text.FormatInvariant(classification == OutputDifferenceClassifications.PreservedReference
                ? "ReportDifferencePreservedReason" : "ReportDifferenceUnknownReason", row.Range, 4), row.Reason);
            Assert.Equal(3, row.Reason.Split('\n').Length);
            Assert.Contains(row.Range, row.Reason, StringComparison.Ordinal);
            ReportHexDiffRangeViewModel range = Assert.IsType<ReportHexDiffRangeViewModel>(report.HexDiff.SelectedRange);
            Assert.Equal(text.Format("ReportHexDiffMissingReplay", range.DisplayRange, "changes.json"), range.ReplayCoverage);
            Assert.Equal(text.Format("ReportHexDiffReviewRange", range.DisplayRange), range.Result);
            Assert.Equal(3, range.ReplayCoverage.Split('\n').Length);
            Assert.Equal(3, range.Result.Split('\n').Length);
            Assert.DoesNotContain("reported-output", range.Result, StringComparison.Ordinal);
            Assert.DoesNotContain("reported-output", range.ReplayCoverage, StringComparison.Ordinal);
            Assert.Contains("reported-output", range.Tooltip, StringComparison.Ordinal);
            Assert.Contains(range.Reason, range.Tooltip, StringComparison.Ordinal);
            Assert.Contains(range.DisplayRange + " · " + range.ChangedSummary, range.Tooltip,
                StringComparison.Ordinal);
            Assert.Contains(range.Result, range.Tooltip, StringComparison.Ordinal);
            Assert.DoesNotContain("\n", range.Reason, StringComparison.Ordinal);
            root["Output"]!["Size"] = 3;
            var invalid = ReportReviewViewModel.FromJson(
                root.ToJsonString(), "invalid-bounds.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(text.FormatInvariant("ReportHexDiffInvalidRange", 3, "invalid-bounds.json"),
                invalid.HexDiff.AvailabilityDetail);
        }
        JsonNode hashes = JsonNode.Parse(CompositionRunReportJson.Serialize(CreateHistoricalReplaceInspectionResult()))!;
        JsonNode hashRange = hashes["OutputDifferences"]![0]!;
        hashRange["BeforeHexPreview"] = null;
        hashRange["AfterHexPreview"] = null;
        var hashReport = ReportReviewViewModel.FromJson(
            hashes.ToJsonString(), "hash-only.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        ReportLineViewModel hashRow = Assert.Single(hashReport.OutputDifferences);
        Assert.Equal(chinese ? "來源位元組已複製至DP 替換資料。" : "Source bytes copied into DP payload.", hashRow.Reason);
        Assert.Contains(chinese ? "審查" : "review", text.Get("ReportDifferenceReviewRequired"), StringComparison.Ordinal);
        Assert.Contains(chinese ? "審查" : "review", text.Get("ReportDifferenceReviewBadge"), StringComparison.Ordinal);
        Assert.Contains(chinese ? "審查" : "review", text.Get("ReportDifferenceNeedsReview"), StringComparison.Ordinal);
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        JsonNode mismatchRoot = JsonNode.Parse(CompositionRunReportJson.Serialize(result))!;
        mismatchRoot["RunId"] = "other-run";
        var mismatch = ReportReviewViewModel.FromJson(mismatchRoot.ToJsonString(), "mismatch.json", null,
            language, result.InspectionSnapshot, TestContext.Current.CancellationToken);
        Assert.True(mismatch.HexDiff.IsReportedRangeMode);
        Assert.Equal(mismatch.HexDiff.AvailabilityDetail, mismatch.HexDiff.AvailabilitySummary);
        Assert.DoesNotContain(result.OutputSha256, mismatch.HexDiff.AvailabilitySummary, StringComparison.Ordinal);
        Assert.Equal(text.FormatInvariant("ReportHexDiffSessionMismatch", result.OutputSize,
            result.InspectionSnapshot!.OutputBytes.Length), mismatch.HexDiff.AvailabilityDetail);
        string[] mismatchLines = mismatch.HexDiff.AvailabilityDetail.Split('\n');
        Assert.Equal(3, mismatchLines.Length);
        Assert.DoesNotContain("SHA-256", mismatchLines[1], StringComparison.Ordinal);
        Assert.DoesNotContain("SHA-256", mismatchLines[2], StringComparison.Ordinal);
        Assert.Equal(text.FormatInvariant("ReportHexDiffSessionMismatchDiagnostic", "other-run", result.OutputSize,
            ReportReviewViewModel.Shorten(result.OutputSha256, 16), result.InspectionSnapshot.RunId,
            result.InspectionSnapshot.OutputBytes.Length,
            ReportReviewViewModel.Shorten(result.InspectionSnapshot.OutputSha256, 16)),
            mismatch.HexDiff.AvailabilityDiagnostic);
        Assert.Contains("SHA-256", mismatch.HexDiff.AvailabilityDiagnostic, StringComparison.Ordinal);
    }
}
