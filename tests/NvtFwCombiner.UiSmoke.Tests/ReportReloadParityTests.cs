// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Preserves independent report projection comparison diagnostics after source retirement.</summary>
public sealed class ReportReloadParityTests
{
    /// <summary>A nested evidence change fails at its property path rather than being normalized away.</summary>
    [Fact]
    public void ProjectionComparisonRetainsNestedDifferencePaths()
    {
        ReportReviewViewModel report = ReportReviewViewModel.FromJson(
            ReportJsonSamples.ReplaceWithAcceptedOutputDifferences(), "report.json", cancellationToken: TestContext.Current.CancellationToken);
        JsonObject expected = JsonSerializer.SerializeToNode(report)!.AsObject();
        JsonObject actual = expected.DeepClone().AsObject();
        actual["OutputDifferences"]![0]!["Reason"] = "changed-evidence";

        Exception? failure = Record.Exception(() =>
            DeliveredReportComparison.AssertEqual(expected, actual, "Reload"));

        Assert.NotNull(failure);
        Assert.Contains("Reload.OutputDifferences[0].Reason", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Reordering lazy report rows fails at their indexed property path.</summary>
    [Fact]
    public void ProjectionComparisonRetainsCollectionOrder()
    {
        ReportReviewViewModel report = ReportReviewViewModel.FromJson(
            ReportJsonSamples.ReplaceWithManyOutputDifferences(count: 2, sectionCount: 1), "report.json",
            cancellationToken: TestContext.Current.CancellationToken);
        JsonObject expected = JsonSerializer.SerializeToNode(report)!.AsObject();
        JsonObject actual = expected.DeepClone().AsObject();
        JsonArray rows = actual["OutputDifferences"]!.AsArray();
        JsonNode first = rows[0]!.DeepClone();
        rows[0] = rows[1]!.DeepClone();
        rows[1] = first;

        Exception? failure = Record.Exception(() =>
            DeliveredReportComparison.AssertEqual(expected, actual, "Reload"));

        Assert.NotNull(failure);
        Assert.Contains("Reload.OutputDifferences[0].", failure.Message, StringComparison.Ordinal);
    }
}
