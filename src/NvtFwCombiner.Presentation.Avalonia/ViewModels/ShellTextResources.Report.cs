// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string RunDateColumn => Get(nameof(RunDateColumn));
    public string RunTypeColumn => Get(nameof(RunTypeColumn));
    public string RunResultColumn => Get("ResultLabel");
    public string RunIssuesColumn => Get(nameof(RunIssuesColumn));
    public string RunReportsSelectHint => Get(nameof(RunReportsSelectHint));
    public string LoadRunReportLabel => Get(nameof(LoadRunReportLabel));
    public string BackToRunReportsLabel => Get("RunReportsLabel");

    public string GetRunReportCount(int count)
    {
        return FormatInvariant("RunReportCount", count);
    }

    public string DeleteHistoryTitle => Get(nameof(DeleteHistoryTitle));
    public string DeleteHistoryDetail => Get(nameof(DeleteHistoryDetail));
    public string DeleteHistoryConfirmLabel => Get("DeleteLabel");
    public string ClearHistoryTitle => Get(nameof(ClearHistoryTitle));
    public string ClearHistoryDetail => Get(nameof(ClearHistoryDetail));
    public string ReportToastTitle => Get(nameof(ReportToastTitle));
    public string ReplaceSelectionTitle => Get(nameof(ReplaceSelectionTitle));
    public string CloseSelectionTooltip => Get(nameof(CloseSelectionTooltip));
    public string SelectedReplacementsTitle => Get(nameof(SelectedReplacementsTitle));
    public string RequiredBeforeBuildTitle => Get(nameof(RequiredBeforeBuildTitle));
    public string CloseLabel => Get(nameof(CloseLabel));
    public string SaveReportLabel => Get(nameof(SaveReportLabel));
    public string BuildCompletedTitle => Get(nameof(BuildCompletedTitle));
    public string LatestOutputOpenFolderLabel => Get(nameof(LatestOutputOpenFolderLabel));
    public string LatestOutputActionLabel => Get(nameof(LatestOutputActionLabel));
    public string FileRevealFailedTitle => Get(nameof(FileRevealFailedTitle));
    public string FileRevealFailedDetail => Get(nameof(FileRevealFailedDetail));

    /// <summary>Shows the selected output name without exposing its full path in the toast.</summary>
    internal string FormatFileRevealFailedDetail(string fileName)
    {
        if (fileName.Length == 0)
        {
            return string.Join("\n", FileRevealFailedDetail.Split('\n').Skip(1));
        }

        return Format(nameof(FileRevealFailedDetail), fileName);
    }
    public string CloseReportTooltip => Get(nameof(CloseReportTooltip));
    public string ReportHistoryTitle => Get("RunReportsLabel");
    public string BackToReportLabel => Get(nameof(BackToReportLabel));
    public string ClearAllLabel => Get(nameof(ClearAllLabel));
    public string ClearHistoryLabel => Get(nameof(ClearHistoryLabel));
    public string ClearHistoryTooltip => Get(nameof(ClearHistoryTooltip));
    public string NoReportHistoryLabel => Get(nameof(NoReportHistoryLabel));
    public string RunLabel => Get(nameof(RunLabel));
    public string OutputLabel => Get(nameof(OutputLabel));
    public string RunResultReportReadyLabel => Get(nameof(RunResultReportReadyLabel));
    public string OutputImpactLabel => Get(nameof(OutputImpactLabel));
    public string NextActionLabel => Get(nameof(NextActionLabel));
    public string ChangeReviewTitle => Get(nameof(ChangeReviewTitle));
    public string EvidenceTitle => Get(nameof(EvidenceTitle));
    public string TraceLabel => Get(nameof(TraceLabel));
    public string ReportTabInputs => Get(nameof(ReportTabInputs));
    public string ReportTabChanges => Get(nameof(ReportTabChanges));
    public string ReportTabOperations => Get(nameof(ReportTabOperations));
    public string ReportTabPostbuild => Get(nameof(ReportTabPostbuild));
    public string ReportTabIssues => Get("IssuesLabel");
    public string ReportTabRaw => Get(nameof(ReportTabRaw));
    public string RawReportTitle => Get(nameof(RawReportTitle));
    public string RawReportDetail => Get(nameof(RawReportDetail));
    public string RunMetadataTitle => Get(nameof(RunMetadataTitle));
    public string ReportFileLabel => Get(nameof(ReportFileLabel));
    public string FileLabel => Get(nameof(FileLabel));
    public string SizeLabel => Get(nameof(SizeLabel));
    public string StateLabel => Get(nameof(StateLabel));
    public string StatusLabel => Get(nameof(StatusLabel));
    public string ArtifactPathLabel => Get(nameof(ArtifactPathLabel));
    public string InputsAndHashesTitle => Get("InputFilesTitle");
    public string EmptyInputsMessage => Get(nameof(EmptyInputsMessage));
    public string EmptyByteChangesMessage => Get(nameof(EmptyByteChangesMessage));
    public string HexDiffViewportTitle => Get(nameof(HexDiffViewportTitle));
    public string HexDiffShowOriginalRowsLabel => Get(nameof(HexDiffShowOriginalRowsLabel));
    public string HexDiffOriginalRowLabel => Get(nameof(HexDiffOriginalRowLabel));
    public string HexDiffRangeScrollAutomationName => Get(nameof(HexDiffRangeScrollAutomationName));
    public string HexDiffRangeNavigatorTitle => Get(nameof(HexDiffRangeNavigatorTitle));
    public string HexDiffRangeNavigatorDetail => Get(nameof(HexDiffRangeNavigatorDetail));
    public string HexDiffResizeAutomationName => Get(nameof(HexDiffResizeAutomationName));
    public string HexDiffWhyLabel => Get(nameof(HexDiffWhyLabel));
    public string BinInspectorRangeScrollAutomationName => Get(nameof(BinInspectorRangeScrollAutomationName));
    public string RangeLabel => Get(nameof(RangeLabel));
    public string ResultLabel => Get(nameof(ResultLabel));
    public string DetailLabel => Get(nameof(DetailLabel));
    public string ChangedRangesTitle => Get(nameof(ChangedRangesTitle));
    public string EmptyOperationsMessage => Get(nameof(EmptyOperationsMessage));
    public string OperationStepsTitle => Get(nameof(OperationStepsTitle));
    public string KindLabel => Get(nameof(KindLabel));
    public string SourceLabel => Get(nameof(SourceLabel));
    public string EmptyPostbuildMessage => Get(nameof(EmptyPostbuildMessage));
    public string HeaderRefreshTraceTitle => Get(nameof(HeaderRefreshTraceTitle));
    public string EmptyIssuesMessage => Get(nameof(EmptyIssuesMessage));
    public string NoActionRequiredTitle => Get(nameof(NoActionRequiredTitle));
    public string IssuesAndWarningsTitle => Get(nameof(IssuesAndWarningsTitle));
    public string RangeTableTitle => Get(nameof(RangeTableTitle));
    public string AddressSpaceLabel => Get(nameof(AddressSpaceLabel));
    public string CopyCommandTooltip => Get(nameof(CopyCommandTooltip));
    public string CopyRawReportTooltip => Get(nameof(CopyRawReportTooltip));
    public string ReportCopyFailedTitle => Get(nameof(ReportCopyFailedTitle));
    public string ReportCopyFailedDetail => Get(nameof(ReportCopyFailedDetail));
    public string DeleteReportTooltip => Get(nameof(DeleteReportTooltip));

    internal string FormatReportInputFacts(InputDiagnosticEvidence? evidence, string? fileName, bool truncated)
    {
        string? read = evidence?.ActualLength is { } length ? FormatInvariant("ReportDiagnosticRead", length) : null;
        string? boundary = truncated
            ? evidence?.SourceRange is { } range ? FormatInvariant("ReportDiagnosticRange", $"[0x{range.Start:X}, 0x{range.EndExclusive:X})") : null
            : evidence?.RequiredEndExclusive is { } end ? FormatInvariant("ReportDiagnosticEnd", $"0x{end:X}") : null;
        return string.Join(" · ", new[] { fileName, read, boundary }.OfType<string>());
    }
}

#pragma warning restore CS1591
