// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The existing report issue row displays localized overlap help and the original addresses and slots.</summary>
public sealed class ExclusiveMergeWarningTextTests
{
    /// <summary>Live and reopened warnings preserve their severity and address evidence in both languages.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualOverlapWarningRetainsLocalizedHelpAndOriginalAddresses(bool chinese)
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output", 8, 0xFF),
            [new AddressSpace("a", 1, AddressSpaceMutability.Immutable),
                new AddressSpace("b", 1, AddressSpaceMutability.Immutable),
                new AddressSpace("output", 8, AddressSpaceMutability.Mutable)],
            [CompositionOperation.ExclusiveMerge("merge", 0, "output",
                [new ExclusiveMergeSlot("left", "a", new ByteRange(0, 1), new ByteRange(4, 1)),
                    new ExclusiveMergeSlot("right", "b", new ByteRange(0, 1), new ByteRange(4, 1))],
                OverlapPolicy.Reject, "Synthetic warning")]);
        CompositionExecutionResult execution = CompositionEngine.Execute(plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["a"] = [0], ["b"] = [0] }));
        CompositionIssue issue = Assert.Single(execution.Issues);
        CompositionRunReport report = ReportInputFeedbackTests.Report([issue], inputs:
            [new("a", "left", 1, "aa", "one.bin"), new("b", "right", 1, "bb", "two.bin")]);
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;

        ReportReviewViewModel live = ReportReviewViewModel.FromReportCancellable(report, "live", null, null,
            language, TestContext.Current.CancellationToken);
        ReportReviewViewModel reopened = ReportReviewViewModel.FromJson(
            ReportInputFeedbackTests.Json(report), "warning.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        ReportLineViewModel row = Assert.Single(live.Issues);
        ReportLineViewModel loaded = Assert.Single(reopened.Issues);

        Assert.True(live.HasWarningsWithoutBlockingIssues);
        Assert.Equal(0, live.BlockingIssueCount);
        Assert.Equal(CompositionIssueSeverity.Warning, row.Severity);
        Assert.Contains(chinese ? "相同值" : "same value", row.IssueSummary, StringComparison.Ordinal);
        Assert.Equal("one.bin, two.bin · [0x4, 0x5)" + Environment.NewLine +
            ShellTextResources.For(language).Get("ExclusiveMergeDetail"), row.Detail);
        Assert.EndsWith(issue.Message, row.CodeBlock, StringComparison.Ordinal);
        Assert.Contains("output", row.CodeBlock, StringComparison.Ordinal);
        Assert.Contains("[0x4, 0x5)", row.CodeBlock, StringComparison.Ordinal);
        Assert.Contains("left, right", row.CodeBlock, StringComparison.Ordinal);
        Assert.Equal((row.Title, row.Detail, row.Meta, row.Severity, row.CodeBlock),
            (loaded.Title, loaded.Detail, loaded.Meta, loaded.Severity, loaded.CodeBlock));
    }
}
