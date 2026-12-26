namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellTextResourceTests
{
    // Single-line resources that a surface shows as the title of a message. A multi-line resource needs no entry.
    private static readonly string[] SingleLineMessageTitles =
    [
        "AbFormatConfigurationInvalid", "AbFormatFeatureDisabled", "AbFormatInputInvalid", "AbFormatNotDeclared",
        "AbFormatRouteMismatch", "AbFormatRouteUnavailable", "AbFormatTopologyRequired", "AbFormatTopologyUnexpected",
        "AbPrimaryUnreadableNoInput", "AbPrimaryMismatch", "AbPrimaryUnreadable", "AbTpSourceGeometryInvalid",
        "AbTpTopologyMismatch", "AbTpTopologySelectionMismatch", "BuildBlockerUnknown", "CatalogLoadingFailedTitle",
        "FileDropRejectedTitle", "FileRevealFailedTitle", "FirmwareInspectionFailedTitle", "FirmwareNumberMismatchTitle",
        "MappingCountExceeded", "MappingFileSizeExceeded", "MappingIncomplete", "MappingInputDuplicate",
        "MappingInputResourceMissing", "MappingLimitsEmpty", "MappingSlotLengthRejected", "MappingSlotMissing",
        "MappingSourceOutOfBounds", "MappingTargetIntersection", "MappingTargetOutOfBounds", "MappingTotalWriteExceeded",
        "MemoryLayoutUnavailableTitle", "MemoryLayoutInputBlocked", "MemoryReviewInput",
        "MergeCompilationRefused", "MergeIssueMappingRefused", "MergeIssueOutputName", "MergeIssueTpSvnNotStamped",
        "NavigationClearTitle", "ReportCheckBase", "ReportCheckIcAndRoles", "ReportCopyFailedTitle",
        "ReportFixInputSize", "ReportLoadError", "ReportLoadFailedStatus", "ReportPartialDelivery", "ReportSelectCtrlRam",
        "ReportStartWithIssue", "ReportStartupFailed", "ReportStartupInputFailed", "ReportTruncatedTitle",
        "ScriptOutputLengthChanged", "ScriptRunRefused", "SupportMatrixColdStartTitle", "SupportMatrixEmptyTitle",
        "TpChipCountRequired", "TpChipCountUnreadable", "StandardLdcDpTooShort", "SelectedFileUnavailable"
    ];

    /// <summary>A message title is a sentence. A line written as a label and a value is a fact, not a title.</summary>
    [Theory]
    [InlineData("ShellText.resx", ": ", ".?!")]
    [InlineData("ShellText.zh-Hant.resx", "：", "。？！")]
    public void MessageTitlesEndWithAFullStop(string fileName, string labelSeparator, string endMarks)
    {
        Dictionary<string, string> resources = ReadResources(fileName);
        IEnumerable<string> multiLineTitles = resources.Values.Where(static value => value.Contains('\n'))
            .Select(static value => value.ReplaceLineEndings("\n").Split('\n')[0])
            .Where(line => line != "{0}" && !line.Contains(labelSeparator, StringComparison.Ordinal) &&
                !line.Contains(" · ", StringComparison.Ordinal));
        // A title may end in a placeholder that appends its own lines after the full stop.
        IEnumerable<string> titles = multiLineTitles.Concat(SingleLineMessageTitles.Select(key => resources[key]))
            .Select(title => title.Length > 3 && title.EndsWith("{0}", StringComparison.Ordinal) &&
                endMarks.Contains(title[^4]) ? title[..^3] : title);

        Assert.All(titles, title => Assert.True(endMarks.Contains(title[^1]), title));
    }
}
