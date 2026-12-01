namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Freezes existing ReportProtocol references until their semantic owners absorb them.</summary>
public sealed partial class PresentationBoundaryTests
{
    /// <summary>New references and stale allowances both fail; existing logic is not moved by this guard.</summary>
    [Fact]
    public void UiLogicReportProtocolReferencesRemainWithinDeletionOnlyBaseline()
    {
        (string Path, string Symbol, int Count)[] allowed = UiReportProtocolLogicAllowances;

        Assert.InRange(allowed.Length, 0, 35);
        Assert.InRange(allowed.Sum(reference => reference.Count), 0, 57);
        Assert.Empty(UiLogicMismatchMessages(allowed, ReadUiLogicReferences(UiReportProtocolLogicRule())));
    }

    /// <summary>The ReportProtocol detector rejects unlisted semantic operations, including formatting variants.</summary>
    [Theory]
    [InlineData("System.Text.Json.JsonDocument . Parse (payload);", "JsonDocument.Parse")]
    [InlineData("root.TryGetProperty(name, out value);", "root.TryGetProperty")]
    [InlineData("candidate.MatchesDifferenceEvidence(range);", "candidate.MatchesDifferenceEvidence")]
    public void UiLogicReportProtocolDetectorFindsNewViolations(string source, string symbol)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(symbol);
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiReportProtocolLogicRule(), [("Unlisted.cs", source)]);

        Assert.Equal(symbol, Assert.Single(actual).Symbol);
        Assert.NotEmpty(UiLogicMismatchMessages([], actual));
    }

    // Owner-approved existing references only. Delete migrated pairs and lower counts/ceilings together.
    // Never add, transfer, rename, or increase an allowance to make new Presentation policy pass.
    private static (string Path, string Symbol, int Count)[] UiReportProtocolLogicAllowances =>
    [
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "CompositionRunReportJson.Serialize", 1),
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "CompositionRunReportJson.SerializeDiagnosticPreview", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportHexDiffViewModel.cs",
            "OutputDifferenceReplaySegment.CreateWithAlignedContext", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportHistoryEntryViewModel.cs",
            "JsonDocument.Parse", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportPresentationViewModel.History.cs",
            "CompositionRunReportJson.AssessReadCompleteness", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportPresentationViewModel.History.cs",
            "JsonDocument.Parse", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Factory.cs",
            "CompositionRunReportJson.AssessReadCompleteness", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Factory.cs",
            "CompositionRunReportJson.ReadCapabilitySummary", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Factory.cs",
            "JsonDocument.Parse", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.InputDiagnostics.cs",
            "entry.TryGetProperty", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.InputDiagnostics.cs",
            "evidence.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.InputDiagnostics.cs",
            "rangeValue.GetProperty", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.InputDiagnostics.cs",
            "rangeValue.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.InputDiagnostics.cs",
            "root.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.InputDiagnostics.cs",
            "value.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.JsonHelpers.cs",
            "element.TryGetProperty", 4),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Operations.cs",
            "command.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Operations.cs",
            "operation.TryGetProperty", 3),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Operations.cs",
            "root.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "candidate.MatchesDifferenceEvidence", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "candidate.MatchesPersistableAlignedContext", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "difference.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "JsonDocument.Parse", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "OutputDifferenceReplaySegment", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "ParseHexDiffReplay", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "segment.MatchesDifferenceEvidence", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "segment.MatchesPersistableAlignedContext", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferences.cs",
            "difference.TryGetProperty", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferences.cs",
            "JsonDocument.Parse", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferences.cs",
            "range.TryGetProperty", 3),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferences.cs",
            "root.TryGetProperty", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Parsing.cs",
            "envelope.TryGetProperty", 3),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Parsing.cs",
            "output.TryGetProperty", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Parsing.cs",
            "root.TryGetProperty", 8),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.Summary.cs",
            "CompositionRunReportJson.AssessReadCompleteness", 1),
    ];
}

