using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReportReviewHistoryTests
{
    /// <summary>Current and reopened reports project identical bytes through the shared viewport.</summary>
    [Fact]
    public void ReportHexDiffUsesVerifiedAndPersistedReplayBytes()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        var report = ReportReviewViewModel.FromJson(
            CompositionRunReportJson.Serialize(result),
            "preview report",
            outputArtifactPath: null,
            ShellLanguage.English,
            result.InspectionSnapshot,
            TestContext.Current.CancellationToken);

        Assert.True(report.HexDiff.IsAvailable);
        Assert.True(report.HexDiff.HasDifferenceWorkspace);
        Assert.False(report.HexDiff.IsReportedRangeMode);
        Assert.Equal("Complete Hex Diff", report.HexDiff.AvailabilityTitle);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, report.HexDiff.OutputSpaceId);
        Assert.Equal("reference-image", report.HexDiff.ReferenceSpaceId);
        Assert.Equal(0x40000 / 16, report.HexDiff.TotalRowCount);
        Assert.Same(HexViewportCapabilityProfile.ReportDiff, report.HexDiff.ViewportSnapshot.Profile);
        Assert.InRange(report.HexDiff.ViewportSnapshot.Rows.Count, 1, 12);
        ReportHexDiffRangeViewModel selected = Assert.IsType<ReportHexDiffRangeViewModel>(report.HexDiff.SelectedRange);
        Assert.Equal(ReportFixtureTargetStart, selected.Start);
        Assert.True(selected.IsSelected);
        Assert.Contains("output-image", selected.AccessibleRange, StringComparison.Ordinal);
        Assert.Contains("half-open", selected.AccessibleRange, StringComparison.Ordinal);
        Assert.Equal(
            $"[0x{selected.Start:X6}, 0x{selected.EndExclusive:X6})",
            selected.DisplayRange);
        HexViewportCell currentChangedCell = report.HexDiff.ViewportSnapshot.Rows
            .SelectMany(static row => row.Cells)
            .Single(cell => cell.Address == ReportFixtureTargetStart);
        Assert.Equal((byte)0xA5, currentChangedCell.PrimaryValue);
        _ = Assert.NotNull(currentChangedCell.ComparisonValue);
        Assert.True(currentChangedCell.IsDataChanged);
        Assert.Equal(0, report.HexDiff.RangeScrollMaximum);

        var reopened = ReportReviewViewModel.FromJson(
            CompositionRunReportJson.Serialize(result), "persisted report", cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(reopened.HexDiff.IsAvailable);
        Assert.True(reopened.HexDiff.IsReportedRangeMode);
        Assert.Equal("Replayable Report Hex Diff", reopened.HexDiff.AvailabilityTitle);
        ReportHexDiffRangeViewModel reopenedRange = Assert.IsType<ReportHexDiffRangeViewModel>(
            reopened.HexDiff.SelectedRange);
        Assert.True(reopenedRange.HasReplay);
        Assert.Contains("up to two aligned context rows", reopenedRange.ReplayCoverage, StringComparison.Ordinal);
        HexViewportCell reopenedChangedCell = reopened.HexDiff.ViewportSnapshot.Rows
            .SelectMany(static row => row.Cells)
            .Single(cell => cell.Address == ReportFixtureTargetStart);
        Assert.Equal(currentChangedCell.PrimaryValue, reopenedChangedCell.PrimaryValue);
        Assert.Equal(currentChangedCell.ComparisonValue, reopenedChangedCell.ComparisonValue);
        Assert.Equal(currentChangedCell.Decorations, reopenedChangedCell.Decorations);
        Assert.False(reopened.HexDiff.ViewportSnapshot.ShowComparisonRows);
        Assert.Contains("output 0xA5", reopened.HexDiff.SelectedByteAccessibleLabel, StringComparison.Ordinal);
        Assert.Contains("changed", reopened.HexDiff.SelectedByteAccessibleLabel, StringComparison.Ordinal);
        reopened.HexDiff.ShowOriginalRows = true;
        Assert.True(reopened.HexDiff.ViewportSnapshot.ShowComparisonRows);
        Assert.Contains("original", reopened.HexDiff.SelectedByteAccessibleLabel, StringComparison.Ordinal);
        Assert.Contains("\"Replay\"", CompositionRunReportJson.Serialize(result), StringComparison.Ordinal);
        Assert.DoesNotContain("InspectionSnapshot", CompositionRunReportJson.Serialize(result), StringComparison.Ordinal);

        string noDifferenceJson = ReportJsonSamples.Succeeded(
            runId: result.InspectionSnapshot!.RunId,
            outputSize: result.OutputSize,
            outputSha256: result.OutputSha256,
            compositionKind: "Replace");
        var noDifferenceReport = ReportReviewViewModel.FromJson(
            noDifferenceJson,
            "no difference report",
            outputArtifactPath: null,
            ShellLanguage.English,
            result.InspectionSnapshot,
            TestContext.Current.CancellationToken);
        Assert.True(noDifferenceReport.HexDiff.IsAvailable);
        Assert.False(noDifferenceReport.HexDiff.HasDifferenceWorkspace);
        Assert.True(noDifferenceReport.HexDiff.HasNoViewportBytes);
    }

    /// <summary>The report navigator labels describe navigation, explanation, and mutation detail clearly.</summary>
    [Fact]
    public void ReportHexDiffNavigatorUsesClearLocalizedNavigationLanguage()
    {
        var english = ShellTextResources.For(ShellLanguage.English);
        var traditionalChinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);

        Assert.Equal("Why", english.HexDiffWhyLabel);
        Assert.Equal("Mutation details", english.ChangedRangesTitle);
        Assert.Equal("原因", traditionalChinese.HexDiffWhyLabel);
        Assert.Equal("異動明細", traditionalChinese.ChangedRangesTitle);
    }

    /// <summary>Range cards state the existing acceptance verdict and its consequence without badge-text inference.</summary>
    [Fact]
    public void ReportHexDiffRangeCardsExposeExplicitLocalizedVerdicts()
    {
        ReportLineViewModel detail = new(
            "diff-00000",
            "reported-output",
            "evidence-00000",
            changedSummary: "4 bytes changed",
            reason: "Not accepted by the selected profile; review before release.");
        ReportHexDiffRangeDescriptor reviewDescriptor = new(0, 0, 4, 4, 4, IsAccepted: false);
        ReportHexDiffRangeDescriptor acceptedDescriptor = reviewDescriptor with { IsAccepted = true };

        ReportHexDiffRangeViewModel englishReview = new(
            reviewDescriptor,
            detail,
            "reported-output",
            ShellLanguage.English,
            "report.json");
        ReportHexDiffRangeViewModel englishAccepted = new(
            acceptedDescriptor,
            detail,
            "reported-output",
            ShellLanguage.English,
            "report.json");
        ReportHexDiffRangeViewModel chineseReview = new(
            reviewDescriptor,
            detail,
            "reported-output",
            ShellLanguage.ChineseTraditional,
            "report.json");

        Assert.Equal("Review required", englishReview.Status);
        Assert.Equal(ShellTextResources.Neutral.Format("ReportHexDiffReviewRange", englishReview.DisplayRange), englishReview.Result);
        Assert.Equal("evidence-00000", englishReview.TraceId);
        Assert.Contains("reported-output · evidence-00000", englishReview.Tooltip, StringComparison.Ordinal);
        Assert.Equal("Expected", englishAccepted.Status);
        Assert.Equal("Accepted by the selected profile.", englishAccepted.Result);
        Assert.Equal(ShellTextResources.For(ShellLanguage.ChineseTraditional).Get("ReportHexDiffRangeReview"), chineseReview.Status);
        Assert.Equal(ShellTextResources.For(ShellLanguage.ChineseTraditional).Format("ReportHexDiffReviewRange", chineseReview.DisplayRange), chineseReview.Result);
        Assert.Contains("Review required", englishReview.AccessibleLabel, StringComparison.Ordinal);
    }

    /// <summary>Unverified snapshots and invalid ranges never resurrect preview bytes as a trusted viewport.</summary>
    [Fact]
    public void ReportHexDiffRejectsUnverifiedSnapshotAndRangeIdentity()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        using var source = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        string runId = source.RootElement.GetProperty("RunId").GetString()!;
        (string Name, string Json)[] invalidReports =
        [
            (
                "output SHA mismatch",
                ReportJsonSamples.ReplaceWithOutputDifferenceRanges(
                    runId,
                    result.OutputSize,
                    "different-output-sha",
                    (0, 4, 4, 4))),
            (
                "output size mismatch",
                ReportJsonSamples.ReplaceWithOutputDifferenceRanges(
                    runId,
                    result.OutputSize - 1,
                    result.OutputSha256,
                    (0, 4, 4, 4))),
            (
                "out-of-bounds range",
                ReportJsonSamples.ReplaceWithOutputDifferenceRanges(
                    runId,
                    result.OutputSize,
                    result.OutputSha256,
                    (result.OutputSize - 1, result.OutputSize + 1, 2, 2))),
            (
                "overlapping ranges",
                ReportJsonSamples.ReplaceWithOutputDifferenceRanges(
                    runId,
                    result.OutputSize,
                    result.OutputSha256,
                    (0, 4, 4, 4),
                    (3, 5, 2, 2))),
        ];

        foreach ((string name, string json) in invalidReports)
        {
            var report = ReportReviewViewModel.FromJson(
                json,
                name,
                outputArtifactPath: null,
                ShellLanguage.English,
                result.InspectionSnapshot,
                TestContext.Current.CancellationToken);

            Assert.False(report.HexDiff.IsAvailable);
            Assert.True(report.HexDiff.HasDifferenceWorkspace);
            Assert.False(report.HexDiff.IsReportedRangeMode);
            Assert.True(report.HexDiff.HasNoViewportBytes);
        }
    }

    /// <summary>A legacy preview remains useful in report text but is not presented as replayable bytes.</summary>
    [Fact]
    public void ReportHexDiffMarksLegacyPreviewWithoutReplayUnavailable()
    {
        string json = ReportJsonSamples.ReplaceWithOutputDifferenceRanges(
            "historical-range-preview",
            outputSize: 0x400,
            outputSha256: "historical-output-sha",
            (0x100, 0x140, 0x40, 4));

        var report = ReportReviewViewModel.FromJson(json, "historical report", cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(report.HexDiff.IsAvailable);
        Assert.False(report.HexDiff.IsReportedRangeMode);
        ReportHexDiffRangeViewModel range = Assert.IsType<ReportHexDiffRangeViewModel>(report.HexDiff.SelectedRange);
        Assert.False(range.HasReplay);
        Assert.Equal(ShellTextResources.Neutral.Format("ReportHexDiffMissingReplay", range.DisplayRange,
            "historical report"), range.ReplayCoverage);
        Assert.Equal($"This range cannot be replayed.\nhistorical report: {range.DisplayRange}\nLoad a report with complete range bytes.",
            report.HexDiff.AvailabilityDetail);
        Assert.Empty(report.HexDiff.ViewportSnapshot.Rows);
    }

    /// <summary>Persisted replay bytes are unavailable when either changed bytes or context bytes lose hash identity.</summary>
    [Fact]
    public void ReportHexDiffRejectsTamperedPersistedReplayBytes()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();

        foreach (bool tamperChangedByte in new[] { false, true })
        {
            JsonNode root = JsonNode.Parse(CompositionRunReportJson.Serialize(result))!;
            JsonNode difference = root["OutputDifferences"]!.AsArray()[0]!;
            JsonNode replay = difference["Replay"]!;
            byte[] beforeBytes = Convert.FromBase64String(replay["BeforeBytes"]!.GetValue<string>());
            long replayStart = replay["Range"]!["Start"]!.GetValue<long>();
            long differenceStart = difference["Range"]!["Start"]!.GetValue<long>();
            int tamperIndex = tamperChangedByte
                ? checked((int)(differenceStart - replayStart))
                : 0;
            beforeBytes[tamperIndex] ^= 0xFF;
            replay["BeforeBytes"] = Convert.ToBase64String(beforeBytes);

            var report = ReportReviewViewModel.FromJson(
                root.ToJsonString(), "tampered replay", cancellationToken: TestContext.Current.CancellationToken);

            Assert.False(report.HexDiff.IsAvailable);
            Assert.True(report.HexDiff.HasNoViewportBytes);
        }
    }

    /// <summary>Replay must keep the canonical aligned envelope and its observed changed-byte count.</summary>
    [Fact]
    public void ReportHexDiffRejectsNonCanonicalReplayEvidence()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        JsonNode shortenedRoot = JsonNode.Parse(CompositionRunReportJson.Serialize(result))!;
        JsonNode shortenedDifference = shortenedRoot["OutputDifferences"]!.AsArray()[0]!;
        JsonNode shortenedReplay = shortenedDifference["Replay"]!;
        byte[] before = Convert.FromBase64String(shortenedReplay["BeforeBytes"]!.GetValue<string>())[16..];
        byte[] after = Convert.FromBase64String(shortenedReplay["AfterBytes"]!.GetValue<string>())[16..];
        JsonNode range = shortenedReplay["Range"]!;
        range["Start"] = range["Start"]!.GetValue<long>() + 16;
        range["Length"] = range["Length"]!.GetValue<long>() - 16;
        shortenedReplay["BeforeBytes"] = Convert.ToBase64String(before);
        shortenedReplay["AfterBytes"] = Convert.ToBase64String(after);
        shortenedReplay["BeforeSha256"] = Convert.ToHexStringLower(SHA256.HashData(before));
        shortenedReplay["AfterSha256"] = Convert.ToHexStringLower(SHA256.HashData(after));

        var shortened = ReportReviewViewModel.FromJson(
            shortenedRoot.ToJsonString(), "shortened replay", cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(shortened.HexDiff.IsAvailable);

        JsonNode countRoot = JsonNode.Parse(CompositionRunReportJson.Serialize(result))!;
        countRoot["OutputDifferences"]!.AsArray()[0]!["ChangedByteCount"] = 1;
        var wrongCount = ReportReviewViewModel.FromJson(
            countRoot.ToJsonString(), "wrong changed count", cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(wrongCount.HexDiff.IsAvailable);
    }

    /// <summary>Showing original rows keeps the selected byte visible and readable by assistive technology.</summary>
    [Fact]
    public void ReportHexDiffKeepsSelectionVisibleWhenShowingOriginalRows()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult(changeLength: 0x200);
        ReportHexDiffViewModel diff = ReportReviewViewModel.FromJson(
            CompositionRunReportJson.Serialize(result), "persisted long range",
            cancellationToken: TestContext.Current.CancellationToken).HexDiff;
        Assert.Equal(12, diff.ViewportSnapshot.Rows.Count);
        long address = diff.ViewportSnapshot.Rows[10].Address;
        diff.ViewportInteractionCommand.Execute(new HexViewportInteractionIntent(
            HexViewportInteractionTrigger.Select, address, default));
        Assert.Equal(address, diff.ViewportSnapshot.SelectedAddress);

        diff.ShowOriginalRows = true;

        Assert.Equal(6, diff.ViewportSnapshot.Rows.Count);
        Assert.Equal(address, diff.ViewportSnapshot.SelectedAddress);
        Assert.True(diff.ViewportSnapshot.TryGetVisibleCell(address, out _));
        Assert.Contains($"0x{address:X6}", diff.SelectedByteAccessibleLabel, StringComparison.Ordinal);
    }

    /// <summary>Long persisted ranges scroll inside their replay segment with a bounded physical-row window.</summary>
    [Fact]
    public void ReportHexDiffKeepsLongRangeScrollingLocalAndBounded()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult(changeLength: 0x200);
        var report = ReportReviewViewModel.FromJson(
            CompositionRunReportJson.Serialize(result), "persisted long range", cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(report.HexDiff.IsReportedRangeMode);
        ReportHexDiffRangeViewModel range = Assert.IsType<ReportHexDiffRangeViewModel>(report.HexDiff.SelectedRange);
        Assert.Equal(0x200, range.Length);
        Assert.True(report.HexDiff.RangeScrollMaximum > 0);
        int maximum = report.HexDiff.RangeScrollMaximum;
        report.HexDiff.RangeScrollRow = int.MaxValue;

        Assert.Equal(maximum, report.HexDiff.RangeScrollRow);
        Assert.Equal(12, report.HexDiff.ViewportSnapshot.Rows.Count);
        Assert.True(report.HexDiff.FirstVisibleOffset >= range.Replay!.Range.Start);
        Assert.True(report.HexDiff.ViewportSnapshot.Rows[^1].Cells[^1].Address < range.Replay.Range.EndExclusive);

        report.HexDiff.HandleViewportIntent(new HexViewportInteractionIntent(
            HexViewportInteractionTrigger.Scroll,
            Address: null,
            default,
            Delta: -3));
        Assert.Equal(maximum - 3, report.HexDiff.RangeScrollRow);
        Assert.Same(range, report.HexDiff.SelectedRange);

        report.HexDiff.ShowOriginalRows = true;
        report.HexDiff.RangeScrollRow = 0;
        report.HexDiff.HandleViewportIntent(new HexViewportInteractionIntent(
            HexViewportInteractionTrigger.MoveSelection,
            Address: null,
            Bounds: default,
            Delta: HexViewportSnapshot.BytesPerRow * 4));

        long keyboardSelection = Assert.IsType<long>(report.HexDiff.ViewportSnapshot.SelectedAddress);
        Assert.True(report.HexDiff.RangeScrollRow > 0);
        Assert.Contains(
            report.HexDiff.ViewportSnapshot.Rows.SelectMany(static row => row.Cells),
            cell => cell.Address == keyboardSelection);

        report.HexDiff.RangeScrollRow = int.MaxValue;

        Assert.Equal(6, report.HexDiff.ViewportSnapshot.Rows.Count);
        Assert.Equal(
            range.Replay.Range.EndExclusive - 1,
            report.HexDiff.ViewportSnapshot.Rows[^1].Cells[^1].Address);
    }

    /// <summary>A 10,000-range report exposes lazy rows for a virtualized semantic navigator.</summary>
    [Fact]
    public void ReportHexDiffKeepsLargeRangeNavigationBounded()
    {
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        using var source = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        string runId = source.RootElement.GetProperty("RunId").GetString()!;
        string json = ReportJsonSamples.ReplaceWithManyOutputDifferences(
            count: 10_000,
            sectionCount: 8,
            runId: runId,
            outputSize: result.OutputSize,
            outputSha256: result.OutputSha256);

        var report = ReportReviewViewModel.FromJson(
            json,
            "large report",
            outputArtifactPath: null,
            ShellLanguage.English,
            result.InspectionSnapshot,
            TestContext.Current.CancellationToken);

        Assert.True(report.HexDiff.IsAvailable);
        Assert.Equal(10_000, report.HexDiff.Ranges.Count);
        Assert.Equal(1, report.HexDiff.MaterializedRangeCount);
        Assert.InRange(report.HexDiff.ViewportSnapshot.Rows.Count, 1, 12);
        ItemsSourceView avaloniaItems = ItemsSourceView.GetOrCreate(report.HexDiff.Ranges);
        Assert.Equal(10_000, avaloniaItems.Count);
        Assert.Equal(1, report.HexDiff.MaterializedRangeCount);
        ReportHexDiffRangeViewModel first = report.HexDiff.Ranges[0];
        Assert.Same(first, report.HexDiff.SelectedRange);

        ReportHexDiffRangeViewModel distantSelection = report.HexDiff.Ranges[9_000];
        Assert.Equal(2, report.HexDiff.MaterializedRangeCount);
        report.HexDiff.SelectRangeCommand.Execute(distantSelection);
        Assert.Same(distantSelection, report.HexDiff.SelectedRange);
        Assert.False(first.IsSelected);
        Assert.True(distantSelection.IsSelected);
        Assert.Equal(2, report.HexDiff.MaterializedRangeCount);

        var independentReport = ReportReviewViewModel.FromJson(
            json,
            "independent large report",
            outputArtifactPath: null,
            ShellLanguage.English,
            result.InspectionSnapshot,
            TestContext.Current.CancellationToken);
        ReportHexDiffRangeViewModel foreignRange = independentReport.HexDiff.Ranges[9_000];
        Assert.False(report.HexDiff.SelectRangeCommand.CanExecute(foreignRange));
        report.HexDiff.SelectRangeCommand.Execute(foreignRange);
        Assert.Same(distantSelection, report.HexDiff.SelectedRange);
        Assert.True(distantSelection.IsSelected);
        Assert.False(foreignRange.IsSelected);

        string mismatchedJson = ReportJsonSamples.ReplaceWithManyOutputDifferences(
            count: 1,
            sectionCount: 1,
            runId: "another-run",
            outputSize: result.OutputSize,
            outputSha256: result.OutputSha256);
        var mismatch = ReportReviewViewModel.FromJson(
            mismatchedJson,
            "mismatched report",
            outputArtifactPath: null,
            ShellLanguage.English,
            result.InspectionSnapshot,
            TestContext.Current.CancellationToken);
        Assert.False(mismatch.HexDiff.IsAvailable);
        Assert.True(mismatch.HexDiff.HasNoViewportBytes);
    }

}
