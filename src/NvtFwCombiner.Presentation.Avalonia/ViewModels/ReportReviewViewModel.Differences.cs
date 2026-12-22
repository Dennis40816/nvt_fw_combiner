namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static string CreateByteDifferenceTitle(
        string compositionKind,
        OutputDifferenceProjection outputDifferences,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return outputDifferences.Count == 0
            ? IsReplaceComposition(compositionKind)
                ? text.Get("ReportDifferenceNoChanges")
                : text.Get("ReportDifferenceNoCheck")
            : outputDifferences.HasReviewRequired
                ? text.Get("ReportDifferenceReviewRequired")
                : text.Get("ReportDifferenceExpected");
    }

    private static string CreateByteDifferenceDetail(
        string compositionKind,
        OutputDifferenceProjection outputDifferences,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return outputDifferences.Count == 0
            ? IsReplaceComposition(compositionKind)
                ? text.Get("ReportDifferenceNoChangesDetail")
                : text.Get("ReportDifferenceNoCheckDetail")
            : outputDifferences.HasReviewRequired
                ? text.FormatInvariant("ReportDifferenceReviewDetail", outputDifferences.AcceptedCount, outputDifferences.Count)
                : text.Get("ReportDifferenceExpectedDetail");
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

    private static bool IsReplaceComposition(string compositionKind)
    {
        return string.Equals(compositionKind, "Replace", StringComparison.OrdinalIgnoreCase);
    }
}
