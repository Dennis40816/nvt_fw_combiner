using System.Text.Json.Nodes;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Restores older v1 rows alongside the current report.</summary>
public sealed class ReportHistoryRetentionTests
{
    /// <summary>The list counts all recorded issues without rewriting the stored summary.</summary>
    [Fact]
    public async Task V1RowReadsMissingIssueCountFromReport()
    {
        string json = ReportInputFeedbackTests.Json(ReportInputFeedbackTests.Report([
            new("TP_UNIFORM_CONTENT_WARNING", "Repeated input bytes.", severity: "warning"),
            new("input.source-view.incomplete", "Short input."),
        ]));

        ReportPresentationViewModel reports = await RestoreV1HistoryAsync(json);

        ReportHistoryEntryViewModel row = Assert.Single(reports.RunReportEntries, entry => entry.SourceName == "legacy.json");
        Assert.Equal("Stored report", row.Title);
        Assert.Equal("2", row.Issues);
        Assert.True(row.IsError);
        Assert.Null(row.ToSnapshot().Metadata.IssueCount);
    }

    /// <summary>Unreadable warning details leave the stored row visible with an unknown count.</summary>
    [Fact]
    public async Task V1RowStaysListedWhenIssueFactsAreUnreadable()
    {
        const string code = "DP_NONSTANDARD_SIZE_WARNING";
        JsonNode report = JsonNode.Parse(ReportJsonSamples.CtrlRamWarning(issueCode: code))!;
        report["SourceEnvelope"] = new JsonObject
        {
            ["UnexpectedLengthIssueCode"] = code,
            ["ActualOutputLength"] = null,
        };

        ReportPresentationViewModel reports = await RestoreV1HistoryAsync(report.ToJsonString());

        ReportHistoryEntryViewModel row = Assert.Single(reports.RunReportEntries, entry => entry.SourceName == "legacy.json");
        Assert.Equal("Stored report", row.Title);
        Assert.Equal("—", row.Issues);
    }

    /// <summary>A truncated embedded report is skipped without discarding either neighboring row.</summary>
    [Fact]
    public async Task MalformedReportJsonSkipsOnlyThatRow()
    {
        ReportPresentationViewModel reports = await RestoreV1HistoryAsync(ReportJsonSamples.Succeeded()[..^1]);

        Assert.Equal(["newest.json", "oldest.json"], reports.ReportHistoryEntries.Select(entry => entry.SourceName));
    }

    /// <summary>Both saving and restoring skip an oversized older report and keep looking for rows that fit.</summary>
    [Fact]
    public async Task OversizedReportLeavesRoomForSmallerRows()
    {
        int overBudget = checked((int)ReportPresentationViewModel.MaximumReportHistoryStorageBytes + 1);
        IReadOnlyList<ReportHistorySnapshot> snapshots = HistoryWith(ReportJsonSamples.Succeeded().PadRight(overBudget));

        // Give both paths the full input so pruning on save cannot hide a restore regression.
        ReportPresentationViewModel reports = await RestoreAsync(snapshots);
        IReadOnlyList<ReportHistorySnapshot> persisted = SaveAndReload(snapshots);

        Assert.Equal(["newest.json", "oldest.json"], reports.ReportHistoryEntries.Select(entry => entry.SourceName));
        Assert.Equal(["newest.json", "oldest.json"], persisted.Select(snapshot => snapshot.SourceName));
    }

    private static IReadOnlyList<ReportHistorySnapshot> HistoryWith(string reportJson)
    {
        ReportHistoryMetadataSnapshot metadata = ReportHistoryMetadataSnapshot.Empty with { Title = "Stored report", Status = "Stored" };
        return [
            new("newest.json", ReportJsonSamples.Succeeded(runId: "newest"), string.Empty),
            new("legacy.json", reportJson, string.Empty, metadata),
            new("oldest.json", ReportJsonSamples.Succeeded(runId: "oldest"), string.Empty),
        ];
    }

    private static IReadOnlyList<ReportHistorySnapshot> SaveAndReload(IReadOnlyList<ReportHistorySnapshot> snapshots)
    {
        using var workspace = TempWorkspace.Create();
        string path = ReportHistoryFileStore.PathIn(workspace.Root);
        ReportHistoryTestStore.Save(path, snapshots);
        return ReportHistoryTestStore.Load(path);
    }

    private static Task<ReportPresentationViewModel> RestoreV1HistoryAsync(string reportJson)
    {
        IReadOnlyList<ReportHistorySnapshot> stored = SaveAndReload(HistoryWith(reportJson));
        ReportHistorySnapshot legacy = Assert.Single(stored, snapshot => snapshot.SourceName == "legacy.json");
        Assert.Equal("Stored report", legacy.Metadata.Title);
        Assert.Null(legacy.Metadata.IssueCount);
        return RestoreAsync(stored);
    }

    private static async Task<ReportPresentationViewModel> RestoreAsync(IReadOnlyList<ReportHistorySnapshot> snapshots)
    {
        ReportPresentationViewModel reports = PresentationTestHost.CreateViewModel().Reports;
        ReportPublicationResult result = await reports.LoadReportHistoryAsync(
            _ => Task.FromResult(snapshots), TestContext.Current.CancellationToken);
        Assert.Equal(ReportPublicationOutcome.Published, result.Outcome);
        return reports;
    }
}
