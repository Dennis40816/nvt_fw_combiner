namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private (string Title, string Detail) CreateByteDifferenceSummary(
        OutputDifferenceProjection differences, ShellTextResources text)
    {
        return differences.Count == 0
            ? _report?.IsReplace == true
                ? (text.Get("ReportDifferenceNoChanges"), text.Get("ReportDifferenceNoChangesDetail"))
                : (text.Get("ReportDifferenceNoCheck"), text.Get("ReportDifferenceNoCheckDetail"))
            : differences.HasReviewRequired
                ? (text.Get("ReportDifferenceReviewRequired"),
                    text.FormatInvariant("ReportDifferenceReviewDetail", differences.AcceptedCount, differences.Count))
                : (text.Get("ReportDifferenceExpected"), text.Get("ReportDifferenceExpectedDetail"));
    }

    private static string CreateByteDifferenceMeta(
        OutputDifferenceProjection outputDifferences,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return outputDifferences.Count == 0
            ? text.Get("ReportDifferenceNone")
            : text.FormatInvariant("ReportDifferenceExpectedCount", outputDifferences.AcceptedCount, outputDifferences.Count);
    }
}
