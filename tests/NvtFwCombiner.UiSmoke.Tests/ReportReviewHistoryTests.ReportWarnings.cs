using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using System.Text.Json.Nodes;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReportReviewHistoryTests
{
    /// <summary>Report issues use the script name or the recorded input and final output lengths from the audit.</summary>
    [Theory]
    [InlineData("composition.script.sequence-refused", "Failed", "finish.py")]
    [InlineData("composition.script.output-length-changed", "Ran", "Mapping: 16 bytes · Script output: 20 bytes")]
    public void ReportScriptFactsUseRecordedAudit(string code, string disposition, string fact)
    {
        JsonNode root = JsonNode.Parse(ReportJsonSamples.CtrlRamWarning(issueCode: code, severity: "error"))!;
        root["UserScripts"] = new JsonObject
        {
            ["Audit"] = new JsonArray(new JsonObject
            {
                ["Disposition"] = disposition,
                ["Script"] = new JsonObject { ["Name"] = "finish.py" },
                ["OriginalLength"] = 16,
                ["ResultLength"] = 20,
            }),
        };
        ReportReviewViewModel report = ReportReviewViewModel.FromJson(
            root.ToJsonString(), "script.json", cancellationToken: TestContext.Current.CancellationToken);
        Assert.StartsWith(fact + " · No output was published.\n", report.PrimaryIssue.Detail, StringComparison.Ordinal);
    }

    /// <summary>Durable envelope facts survive report projection while older reports keep a specific fallback.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReportDpWarningUsesRecordedEnvelopeAndHistorySummary(bool chinese)
    {
        JsonNode root = JsonNode.Parse(ReportJsonSamples.CtrlRamWarning(
            issueCode: "DP_NONSTANDARD_SIZE_WARNING", message: "DP length advisory."))!;
        root["Inputs"] = new JsonArray(new JsonObject
        {
            ["AddressSpaceId"] = "dp-ab-input",
            ["OriginalFileName"] = "panel.bin",
        });
        root["SourceEnvelope"] = new JsonObject
        {
            ["SourceSlotId"] = "dp-ab-input",
            ["ActualOutputLength"] = 0xC0000,
            ["ExpectedOuterLengths"] = new JsonArray(0x80000, 0x100000),
            ["UnexpectedLengthIssueCode"] = "DP_NONSTANDARD_SIZE_WARNING",
        };
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ReportReviewViewModel report = ReportReviewViewModel.FromJson(
            root.ToJsonString(), "dp-report.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        ReportLineViewModel issue = Assert.Single(report.Issues);
        Assert.StartsWith("panel.bin · ", issue.Detail, StringComparison.Ordinal);
        Assert.Contains("786,432\u00a0" + (chinese ? "位元組" : "bytes"), issue.Detail, StringComparison.Ordinal);
        Assert.Contains("524,288 / 1,048,576\u00a0" + (chinese ? "位元組" : "bytes"), issue.Detail, StringComparison.Ordinal);
        Assert.Contains(chinese ? "此 IC 的預期大小" : "expected size for this IC", report.SummaryIssueDescriptions, StringComparison.Ordinal);

        root["SourceEnvelope"]!["ActualSourceLength"] = 0x40001;
        root["SourceEnvelope"]!["ActualOutputLength"] = 0x80000;
        ReportReviewViewModel extended = ReportReviewViewModel.FromJson(
            root.ToJsonString(), "longer-tp.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains("262,145\u00a0" + (chinese ? "位元組" : "bytes"), Assert.Single(extended.Issues).Detail, StringComparison.Ordinal);

        Assert.True(root.AsObject().Remove("SourceEnvelope"));
        ReportReviewViewModel legacy = ReportReviewViewModel.FromJson(
            root.ToJsonString(), "old-dp-report.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        ReportLineViewModel legacyIssue = Assert.Single(legacy.Issues);
        Assert.Contains(chinese ? "此 IC 的預期大小" : "expected size for this IC", legacyIssue.IssueSummary, StringComparison.Ordinal);
        Assert.DoesNotContain("standard capacity", legacyIssue.IssueSummary, StringComparison.Ordinal);
        Assert.Contains(chinese ? "客製的 OSD" : "customized OSD", legacyIssue.Detail, StringComparison.Ordinal);

        root["InputDiagnostics"] = new JsonArray(new JsonObject
        {
            ["IssueIndex"] = 0,
            ["SlotId"] = "dp-ab-input",
            ["Evidence"] = new JsonObject { ["AddressSpaceId"] = "source", ["ActualLength"] = 0xC0000 },
        });
        ReportReviewViewModel withActualOnly = ReportReviewViewModel.FromJson(
            root.ToJsonString(), "dp-actual-only.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains("786,432\u00a0" + (chinese ? "位元組" : "bytes"), Assert.Single(withActualOnly.Issues).Detail, StringComparison.Ordinal);
    }
    /// <summary>Verifies successful runs with warning diagnostics do not render as blocking issues.</summary>
    [Fact]
    public void ReportReviewSeparatesWarningsFromBlockingIssues()
    {
        string json = ReportJsonSamples.CtrlRamWarning();
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(json, "warning-report.json");

        Assert.Equal("Succeeded · warnings: 1", viewModel.Reports.ReportActionStatus);
        Assert.False(viewModel.Reports.LoadedReport.IsClean);
        Assert.True(viewModel.Reports.LoadedReport.HasWarnings);
        Assert.True(viewModel.Reports.LoadedReport.HasWarningsWithoutBlockingIssues);
        Assert.False(viewModel.Reports.LoadedReport.HasPrimaryIssue);
        Assert.Equal("warning", Assert.Single(viewModel.Reports.LoadedReport.Issues).Severity);
        Assert.Equal(0, viewModel.Reports.LoadedReport.BlockingIssueCount);
        Assert.Equal(1, viewModel.Reports.LoadedReport.WarningCount);
        Assert.Equal(viewModel.Text.Get("ReportTruncatedTitle"), viewModel.Reports.LoadedReport.OutcomeTitle);
        Assert.Equal(viewModel.Text.Get("ReportTruncatedTitle"), viewModel.Reports.LoadedReport.NextStepTitle);
        Assert.Equal(viewModel.Text.Get("ReportTruncatedHint"), viewModel.Reports.LoadedReport.NextStepDetail);
        Assert.Equal("1 warning", Assert.Single(viewModel.Reports.ReportHistoryEntries).IssueSummary);
    }

    /// <summary>Verifies report review uses schema severity before legacy code-based warning fallback.</summary>
    [Fact]
    public void ReportReviewUsesIssueSeverityForWarnings()
    {
        string json = ReportJsonSamples.CtrlRamWarning(
            runId: "ui-smoke-severity-warning",
            issueCode: "processor.review-note",
            message: "Processor completed with a review note.",
            operationId: "run-postbuild");

        var report = ReportReviewViewModel.FromJson(json, "severity-warning.json", cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(report.HasWarningsWithoutBlockingIssues);
        Assert.False(report.HasPrimaryIssue);
        Assert.Equal(0, report.BlockingIssueCount);
        Assert.Equal(1, report.WarningCount);
        Assert.Equal("Succeeded · warnings: 1", report.Status);
        ReportLineViewModel issue = Assert.Single(report.Issues);
        Assert.Equal("processor.review-note", issue.Title);
        Assert.Equal("warning", issue.Severity);
    }

    /// <summary>Verifies older reports without issue severity keep the documented truncation warning behavior.</summary>
    [Fact]
    public void ReportReviewKeepsLegacyTruncationWarningFallback()
    {
        string json = ReportJsonSamples.CtrlRamWarning(
            runId: "ui-smoke-legacy-warning",
            severity: null,
            message: "Input ctrlram-input was truncated.");

        var report = ReportReviewViewModel.FromJson(json, "legacy-warning.json", cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(report.HasWarningsWithoutBlockingIssues);
        Assert.False(report.HasPrimaryIssue);
        Assert.Equal(1, report.WarningCount);
        Assert.Equal("warning", Assert.Single(report.Issues).Severity);
    }
}
