using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Imported data stays readable without inventing a successful run.</summary>
public sealed class ReportImportOutcomeTests
{
    /// <summary>Historical DP wire data remains readable with the production authoring policy.</summary>
    [Fact]
    public void HistoricalDpReplaceReportKeepsIdentityOutputAndWarningWithoutRetainedPolicy()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        string json = ReportJsonSamples.HistoricalDpReplace;
        shell.Reports.LoadReportJson(json, "historical-dp.json");

        ReportReviewViewModel report = shell.Reports.LoadedReport;
        Assert.Equal("nt51950-dp-replace-dp-perspective", report.ProfileId);
        Assert.Equal("NT51950", report.IcId);
        Assert.Equal("dp-replace", report.ModeId);
        Assert.Equal("dp-replace", report.ExperienceId);
        Assert.Equal("historical-dp-replace", report.RunId);
        Assert.Equal("historical-dp.bin", report.OutputFileName);
        Assert.Equal(262144, report.OutputSize);
        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", report.OutputSha256);
        Assert.Equal("Succeeded · warnings: 1", report.Status);
        Assert.Contains("Recorded DP replacement warning.", Assert.Single(report.Issues).CodeBlock, StringComparison.Ordinal);
        Assert.Equal(json, shell.Reports.LoadedReportJson);
        ReportHistoryEntryViewModel entry = Assert.Single(shell.Reports.ReportHistoryEntries);
        Assert.True(entry.IsWarning);
        Assert.False(entry.IsError);
        Assert.Equal(json, entry.ReportJson);
        Assert.Equal("NT51950", entry.Ic);
    }

    /// <summary>Unrecognized/incomplete objects retain exact raw data and a neutral outcome.</summary>
    [Theory]
    [InlineData("{}", "No output")]
    [InlineData("{\"unrelated\":\"not a report\"}", "No output")]
    [InlineData("{\"Issues\":null}", "No output")]
    [InlineData("{\"Issues\":\"invalid\"}", "No output")]
    [InlineData("{\"Operations\":[0]}", "")]
    public async Task IncompleteReportRemainsReadableWithoutSuccess(string json, string expectedOutput)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.Reports.LoadReportJson(json, "incomplete.json");

        Assert.True(shell.Reports.CanOpenReport);
        Assert.Equal(json, shell.Reports.LoadedReportJson);
        Assert.Equal("Unknown", shell.Reports.LoadedReport.Status);
        Assert.Equal(shell.Text.Get("ReportOutcomeUnknown"), shell.Reports.LoadedReport.OutcomeTitle);
        Assert.False(shell.Reports.LoadedReport.IsClean);
        Assert.False(shell.Reports.LoadedReport.HasPrimaryIssue);
        Assert.NotEqual("✓", shell.Reports.LoadedReport.OutcomeIcon);
        Assert.DoesNotContain("succeeded", shell.Reports.LoadedReport.OutcomeAccessibilityLabel, StringComparison.OrdinalIgnoreCase);
        ReportHistoryEntryViewModel entry = Assert.Single(shell.Reports.ReportHistoryEntries);
        Assert.Equal("Unknown", entry.Status);
        Assert.False(entry.IsSuccess);
        Assert.False(entry.IsWarning);
        Assert.False(entry.IsError);
        Assert.Equal(json, entry.ReportJson);
        Assert.Equal(expectedOutput, shell.Reports.LoadedReport.Output);

        shell.SelectedLanguage = "Traditional Chinese";
        await (shell.Reports.RelocalizationTask ?? Task.CompletedTask);

        ReportReviewViewModel localized = shell.Reports.LoadedReport;
        Assert.True(localized.IsOutcomeUnknown);
        Assert.True(localized.IsOutputStateUnknown);
        Assert.Equal(expectedOutput, localized.Output);
        Assert.Equal(shell.Text.Get("ReportIncomplete"), localized.Title);
        Assert.Equal("incomplete.json", localized.Subtitle);
        Assert.Equal(shell.Text.Get("UnknownLabel"), localized.Status);
        Assert.Equal(shell.Text.Get("ReportOutcomeUnknown"), localized.OutcomeAccessibilityLabel);
        Assert.Equal(shell.Text.Get("ReportInspectRaw"), localized.NextStepTitle);
        Assert.Equal(json, shell.Reports.LoadedReportJson);
        Assert.Equal(json, Assert.Single(shell.Reports.ExportReportHistory()).ReportJson);
    }

    /// <summary>The manual/startup file path publishes the same read-only unknown result.</summary>
    [Fact]
    public async Task AsyncImportPreservesUnknownDataWithoutClaimingSuccess()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        ReportPublicationResult result = await shell.Reports.LoadReportFileAsync(
            _ => ValueTask.FromResult("{}"), "incomplete.json", TestContext.Current.CancellationToken);

        Assert.Equal(ReportPublicationOutcome.Published, result.Outcome);
        Assert.Equal("{}", shell.Reports.LoadedReportJson);
        Assert.Equal("Unknown", shell.Reports.LoadedReport.Status);
        Assert.False(Assert.Single(shell.Reports.ReportHistoryEntries).IsSuccess);
    }

    /// <summary>Valid pre-extension run reports keep their existing successful projection.</summary>
    [Fact]
    public void ExistingRunReportKeepsItsSuccessfulOutcome()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        string json = ReportJsonSamples.Succeeded();
        shell.Reports.LoadReportJson(json, "valid.json");

        Assert.Equal("Succeeded", shell.Reports.LoadedReport.Status);
        Assert.True(shell.Reports.LoadedReport.IsClean);
        Assert.True(Assert.Single(shell.Reports.ReportHistoryEntries).IsSuccess);
        Assert.Equal(json, shell.Reports.LoadedReportJson);
    }

    /// <summary>Actual serialized reports preserve info/warning/error and legacy severity fallback.</summary>
    [Theory]
    [InlineData("info", "Succeeded")]
    [InlineData("warning", "Succeeded · warnings: 1")]
    [InlineData("error", "Blocking issues: 1")]
    [InlineData("fatal", "Blocking issues: 1")]
    [InlineData(null, "Blocking issues: 1")]
    public void SerializedReportsKeepIssueOutcomes(string? severity, string expected)
    {
        string json = ReportInputFeedbackTests.Json(ReportInputFeedbackTests.Report(
            [new CompositionIssue("ASSESSMENT", "Recorded issue", "run", severity is "fatal" or null ? "error" : severity)]));
        if (severity is null or "fatal")
        {
            JsonNode root = JsonNode.Parse(json)!;
            if (severity is null)
            {
                _ = root["Issues"]![0]!.AsObject().Remove("Severity");
            }
            else
            {
                root["Issues"]![0]!["Severity"] = severity;
            }
            json = root.ToJsonString();
        }
        var report = ReportReviewViewModel.FromJson(json, "serialized.json", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, report.Status);
        Assert.False(report.IsOutcomeUnknown);
        Assert.Contains("Recorded issue", Assert.Single(report.Issues).CodeBlock, StringComparison.Ordinal);
    }

    /// <summary>Older cached success labels cannot override incomplete raw evidence on any row.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StoredSuccessMetadataIsReassessedForUnknownRaw(bool chinese)
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(
                TestContext.Current.CancellationToken);
            shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(), "control.json");
            ReportHistoryMetadataSnapshot stale = Assert.Single(shell.Reports.ExportReportHistory()).Metadata;
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            IReadOnlyList<ReportHistorySnapshot> snapshots =
            [new("first.json", "{}", string.Empty, stale), new("second.json", "{\"other\":1}", string.Empty, stale)];
            _ = await shell.Reports.LoadReportHistoryAsync(
                _ => Task.FromResult(snapshots), TestContext.Current.CancellationToken);
            string expected = chinese ? "未知" : "Unknown";
            Assert.Equal(2, shell.Reports.ReportHistoryCount);
            Assert.All(shell.Reports.ReportHistoryEntries, entry =>
            {
                Assert.Equal(expected, entry.Status);
                Assert.False(entry.IsSuccess);
                Assert.False(entry.IsWarning);
                Assert.False(entry.IsError);
            });
            await shell.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(shell.Reports.ReportHistoryEntries[1]);
            Assert.Equal(shell.Text.Get("ReportOutcomeUnknown"), shell.Reports.LoadedReport.OutcomeTitle);
            Assert.Equal("{\"other\":1}", shell.Reports.LoadedReportJson);
            Assert.Equal(snapshots.Select(item => item.ReportJson), shell.Reports.ExportReportHistory().Select(item => item.ReportJson));
            shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
            if (shell.Reports.RelocalizationTask is { } relocalization)
            {
                await relocalization;
            }
            Assert.Equal(shell.Text.Get("ReportOutcomeUnknown"), shell.Reports.LoadedReport.OutcomeTitle);
        });
    }
}
