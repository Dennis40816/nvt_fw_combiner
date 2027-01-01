using System.Text.Json;
using NvtFwCombiner.Contracts.Reports;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static ReportDifferencesRead ParseOutputDifferences(
        JsonElement root,
        string reportJson,
        byte[] reportUtf8,
        long outputSize,
        CancellationToken cancellationToken)
    {
        if (!root.TryGetProperty(nameof(OutputDifferences), out JsonElement differences) ||
            differences.ValueKind != JsonValueKind.Array)
        {
            return ReportDifferencesRead.Empty;
        }

        int count = differences.GetArrayLength();
        if (count == 0)
        {
            return ReportDifferencesRead.Empty;
        }

        JsonValueSlice[] slices = IndexOutputDifferences(reportUtf8, cancellationToken);
        if (slices.Length != count)
        {
            throw new JsonException("OutputDifferences JSON indexing did not preserve every report entry.");
        }

        var headers = new ReportDifferenceRead[count];
        int index = 0;
        foreach (JsonElement difference in differences.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            string classification = GetString(difference, "Classification");
            bool hasTypedRange = TryGetHexDiffRange(
                difference,
                out long rangeStart,
                out long rangeLength,
                out long rangeEndExclusive);
            headers[index++] = new ReportDifferenceRead(
                classification,
                ReportDifferenceRead.SelectSectionLabel(
                    GetSemanticString(difference, "ParentLabel"),
                    GetStringOrNull(difference, "SectionLabel"),
                    GetSemanticString(difference, "CategoryLabel")),
                hasTypedRange ? rangeStart : -1,
                rangeLength,
                rangeEndExclusive,
                GetLong(difference, "ChangedByteCount"),
                GetBool(difference, "IsAccepted"));
        }

        return new(headers, (row, withReplay) => ParseDifferenceDetail(reportJson, slices[row], withReplay), outputSize);
    }

    private static ReportDifferenceDetailRead ParseDifferenceDetail(
        string reportJson, JsonValueSlice slice, bool withReplay)
    {
        using var document = JsonDocument.Parse(reportJson.AsMemory(slice.CharStart, slice.CharLength));
        ReportDifferenceDetailRead detail = ReadDifferenceDetail(document.RootElement);
        return withReplay ? AttachReplay(detail, document.RootElement) : detail;
    }

    internal static OutputDifferenceProjection CreateOutputDifferenceProjection(
        ReportDifferencesRead differences,
        string outputSpaceId,
        long outputSize,
        ShellLanguage language,
        string sourceName,
        CancellationToken cancellationToken)
    {
        if (differences.Headers.Count == 0)
        {
            return OutputDifferenceProjection.Empty;
        }

        var items = new OutputDifferenceProjectionItem[differences.Headers.Count];
        for (int index = 0; index < items.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReportDifferenceRead header = differences.Headers[index];
            items[index] = new OutputDifferenceProjectionItem(
                header.Classification,
                header.SectionLabel ?? FormatDifferenceSectionLabel(header.Classification, language),
                new(index, header.Start, header.Length, header.EndExclusive, header.ChangedByteCount,
                    header.IsAccepted && !string.Equals(
                        header.Classification,
                        OutputDifferenceClassifications.Unexpected,
                        StringComparison.Ordinal)));
        }

        var text = ShellTextResources.For(language);
        var rows = new MemoizedIndexedReadOnlyList<ReportLineViewModel>(
            items.Length, index => CreateOutputDifferenceLine(items[index], differences.ReadDetail(index, false), language));
        var groupBySection = new Dictionary<string, DifferenceGroupBuilder>(StringComparer.Ordinal);
        var groupOrder = new List<DifferenceGroupBuilder>();
        var summaryBySection = new Dictionary<string, DifferenceSummaryBuilder>(StringComparer.Ordinal);
        var summaryOrder = new List<DifferenceSummaryBuilder>();
        int acceptedCount = 0;
        for (int index = 0; index < items.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OutputDifferenceProjectionItem item = items[index];
            string groupLabel = string.IsNullOrWhiteSpace(item.SectionLabel)
                ? FormatDifferenceSectionLabel(item.Classification, language)
                : item.SectionLabel;
            if (!groupBySection.TryGetValue(groupLabel, out DifferenceGroupBuilder? group))
            {
                group = new DifferenceGroupBuilder(groupLabel);
                groupBySection.Add(groupLabel, group);
                groupOrder.Add(group);
            }

            string summaryLabel = string.IsNullOrWhiteSpace(item.SectionLabel)
                ? text.Get("ReportDifferenceUnclassified")
                : item.SectionLabel;
            if (!summaryBySection.TryGetValue(summaryLabel, out DifferenceSummaryBuilder? summary))
            {
                summary = new DifferenceSummaryBuilder(summaryLabel);
                summaryBySection.Add(summaryLabel, summary);
                summaryOrder.Add(summary);
            }

            group.SourceIndices.Add(index);
            if (item.Range.IsAccepted)
            {
                group.AcceptedCount++;
                summary.AcceptedCount++;
                acceptedCount++;
            }
            else
            {
                group.ReviewCount++;
                summary.ReviewCount++;
            }
        }

        var groups = new List<ReportDifferenceGroupViewModel>(groupOrder.Count);
        foreach (DifferenceGroupBuilder group in groupOrder)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int groupCount = group.SourceIndices.Count;
            string status = group.ReviewCount == 0
                ? text.FormatInvariant("ReportDifferenceExpectedCount", group.AcceptedCount, groupCount)
                : text.FormatInvariant("ReportDifferenceAcceptedAndReviewCount", group.AcceptedCount, group.ReviewCount);
            groups.Add(new ReportDifferenceGroupViewModel(
                group.SectionLabel,
                FormatDifferenceGroupDetail(groupCount, group.AcceptedCount, group.ReviewCount, language),
                status,
                new IndexedReadOnlyList<ReportLineViewModel>(rows, group.SourceIndices),
                group.IsAccepted,
                language));
        }

        var summaryRows = new List<ReportDifferenceSummaryRowViewModel>(summaryOrder.Count);
        foreach (DifferenceSummaryBuilder summary in summaryOrder)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int summaryCount = checked(summary.AcceptedCount + summary.ReviewCount);
            summaryRows.Add(new ReportDifferenceSummaryRowViewModel(
                summary.SectionLabel,
                summaryCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                summary.IsAccepted ? text.Get("ReportDifferenceExpectedBadge") : text.Get("ReportDifferenceReviewBadge"),
                summary.IsAccepted
                    ? text.Get("ReportDifferenceApproved")
                    : text.Get("ReportDifferenceNeedsReview")));
        }

        return new OutputDifferenceProjection(
            rows,
            groups,
            summaryRows,
            acceptedCount,
            new ReportHexDiffSource(items.Select(item => item.Range), outputSpaceId, differences.RangeCheckSize,
                index => CreateHexDiffRange(
                    items[index], differences.ReadDetail(index, true), outputSpaceId, outputSize, language, sourceName)));
    }

    private static ReportDifferenceDetailRead ReadDifferenceDetail(JsonElement difference)
    {
        return new(
            GetString(difference, "DifferenceId"),
            GetSemanticString(difference, "SubjectLabel"),
            GetSemanticString(difference, "SubjectId"),
            GetSemanticString(difference, "Explanation"),
            difference.TryGetProperty("Explanation", out JsonElement explanation) &&
                explanation.ValueKind == JsonValueKind.String ? explanation.GetString() : null,
            GetString(difference, "Evidence"),
            GetRangeOrNull(difference, "Range"),
            GetString(difference, "BeforeSha256"),
            GetString(difference, "AfterSha256"),
            Replay: null);
    }

    private static ReportLineViewModel CreateOutputDifferenceLine(
        OutputDifferenceProjectionItem item,
        ReportDifferenceDetailRead difference,
        ShellLanguage language)
    {
        ShellTextResources text = ShellTextResources.For(language);
        bool accepted = item.Range.IsAccepted;
        string explanation = string.IsNullOrWhiteSpace(difference.SemanticExplanation)
            ? difference.Explanation ?? string.Empty : difference.SemanticExplanation;
        string range = FormatRange(difference.Range);
        string reason = FormatDifferenceReason(item.Classification, explanation, item.SectionLabel, language,
            range, item.Range.ChangedByteCount);
        string title = !string.IsNullOrWhiteSpace(difference.SubjectLabel)
            ? difference.SubjectLabel
            : difference.DifferenceId;
        return new ReportLineViewModel(
            title,
            reason,
            difference.DifferenceId,
            codeBlock: explanation,
            badges:
            [
                new ReportLineBadgeViewModel(accepted ? text.Get("ReportDifferenceExpectedBadge") : text.Get("ReportDifferenceReviewBadge")),
                new ReportLineBadgeViewModel(FormatDifferenceClassification(item.Classification, language)),
            ],
            facts: CreateOutputDifferenceFacts(
                language,
                reason,
                difference.SubjectId,
                difference.Evidence),
            classification: item.Classification,
            isAccepted: accepted,
            range: range,
            changedSummary: FormatChangedBytes(item.Range.ChangedByteCount, language),
            reason: reason,
            sectionLabel: item.SectionLabel);
    }

    private static string FormatDifferenceClassification(string classification, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return classification switch
        {
            OutputDifferenceClassifications.DeclaredReplacement => text.Get("ReportDifferenceReplacement"),
            OutputDifferenceClassifications.PostbuildCrcHeader => text.Get("ReportDifferenceCrcHeader"),
            OutputDifferenceClassifications.Unexpected => text.Get("ReportDifferenceUnexpected"),
            _ => classification,
        };
    }

    private static bool TryGetHexDiffRange(
        JsonElement difference,
        out long start,
        out long length,
        out long endExclusive)
    {
        start = 0;
        length = 0;
        endExclusive = 0;
        return TryGetRange(difference, "Range") is { } range &&
            range.TryGetProperty("Start", out JsonElement startValue) && startValue.TryGetInt64(out start) &&
            range.TryGetProperty("Length", out JsonElement lengthValue) && lengthValue.TryGetInt64(out length) &&
            range.TryGetProperty("EndExclusive", out JsonElement endValue) && endValue.TryGetInt64(out endExclusive);
    }

    private static string FormatDifferenceGroupDetail(int count, int accepted, int review, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return review == 0
            ? count == 1
                ? text.Get("ReportDifferenceOneFieldUpdate")
                : text.FormatInvariant("ReportDifferenceFieldUpdates", count)
            : text.FormatInvariant("ReportDifferenceFieldUpdatesAndReview", accepted, review);
    }

    private static string FormatDifferenceSectionLabel(string classification, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return classification switch
        {
            OutputDifferenceClassifications.DeclaredReplacement => text.Get("ReportDifferenceDeclaredReplacement"),
            OutputDifferenceClassifications.PostbuildCrcHeader => text.Get("ReportDifferenceHeaderRefresh"),
            OutputDifferenceClassifications.Unexpected => text.Get("ReportDifferenceUnexpectedRange"),
            _ => classification,
        };
    }

    private static string FormatDifferenceReason(
        string classification,
        string? recordedExplanation,
        string sectionLabel,
        ShellLanguage language, string range, long changedByteCount)
    {
        ShellTextResources text = ShellTextResources.For(language);
        return language == ShellLanguage.English && classification == OutputDifferenceClassifications.PostbuildCrcHeader &&
            !string.IsNullOrWhiteSpace(recordedExplanation)
            ? recordedExplanation
            : classification switch
            {
                OutputDifferenceClassifications.DeclaredReplacement => text.Format("ReportDifferenceReplacementReason",
                    string.IsNullOrWhiteSpace(sectionLabel) ? text.Get("ReportDifferenceDefaultRange")
                        : sectionLabel == "DP payload" ? text.Get("ReportDifferenceDpPayload") : sectionLabel),
                OutputDifferenceClassifications.PostbuildCrcHeader => text.Format("ReportDifferencePostbuildReason", NormalizePostbuildSectionForReason(sectionLabel)),
                OutputDifferenceClassifications.PreservedReference => text.FormatInvariant("ReportDifferencePreservedReason", range, changedByteCount),
                _ => text.FormatInvariant("ReportDifferenceUnknownReason", range, changedByteCount),
            };
    }

    private static string NormalizePostbuildSectionForReason(string sectionLabel)
    {
        return string.IsNullOrWhiteSpace(sectionLabel) ? "CRC/header" : sectionLabel;
    }

    private static string FormatChangedBytes(long changedByteCount, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return changedByteCount == 1
            ? text.Get("ReportDifferenceOneByteChanged")
            : text.FormatInvariant("ReportDifferenceBytesChanged", changedByteCount);
    }

    private static string GetSemanticString(JsonElement difference, string propertyName)
    {
        return difference.TryGetProperty("Semantic", out JsonElement semantic) &&
               semantic.ValueKind == JsonValueKind.Object
            ? GetString(semantic, propertyName)
            : string.Empty;
    }

    private static List<ReportLineFactViewModel> CreateOutputDifferenceFacts(
        ShellLanguage language,
        string reason,
        string semanticSubjectId,
        string evidence)
    {
        var text = ShellTextResources.For(language);
        List<ReportLineFactViewModel> facts =
        [
            new ReportLineFactViewModel(text.Get("ReportDifferenceReason"), reason),
        ];
        if (!string.IsNullOrWhiteSpace(semanticSubjectId))
        {
            facts.Add(new ReportLineFactViewModel(text.Get("ReportDifferenceSubjectId"), semanticSubjectId, isTechnical: true));
        }

        facts.Add(new ReportLineFactViewModel(text.Get("ReportDifferenceEvidenceId"), evidence, isTechnical: true));
        return facts;
    }

    internal sealed class OutputDifferenceProjection(
        MemoizedIndexedReadOnlyList<ReportLineViewModel> rows,
        IReadOnlyList<ReportDifferenceGroupViewModel> groups,
        IReadOnlyList<ReportDifferenceSummaryRowViewModel> summaryRows,
        int acceptedCount,
        ReportHexDiffSource hexDiffSource)
    {
        internal static OutputDifferenceProjection Empty { get; } = new(
            new MemoizedIndexedReadOnlyList<ReportLineViewModel>(
                0,
                static _ => throw new InvalidOperationException("An empty projection has no report rows.")),
            [],
            [],
            acceptedCount: 0,
            ReportHexDiffSource.Empty);

        internal MemoizedIndexedReadOnlyList<ReportLineViewModel> Rows { get; } =
            rows ?? throw new ArgumentNullException(nameof(rows));

        internal IReadOnlyList<ReportDifferenceGroupViewModel> Groups { get; } =
            groups ?? throw new ArgumentNullException(nameof(groups));

        internal IReadOnlyList<ReportDifferenceSummaryRowViewModel> SummaryRows { get; } =
            summaryRows ?? throw new ArgumentNullException(nameof(summaryRows));

        internal ReportHexDiffSource HexDiffSource { get; } =
            hexDiffSource ?? throw new ArgumentNullException(nameof(hexDiffSource));

        internal int AcceptedCount { get; } = RequireAcceptedCount(acceptedCount, rows.Count);

        internal int Count => Rows.Count;

        internal bool HasReviewRequired => AcceptedCount != Count;

        internal int MaterializedCount => Rows.MaterializedCount;

        private static int RequireAcceptedCount(int value, int rowCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(acceptedCount));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, rowCount, nameof(acceptedCount));
            return value;
        }
    }

    private sealed class DifferenceGroupBuilder(string sectionLabel)
    {
        internal string SectionLabel { get; } = sectionLabel;

        internal List<int> SourceIndices { get; } = [];

        internal int AcceptedCount { get; set; }

        internal int ReviewCount { get; set; }

        internal bool IsAccepted => ReviewCount == 0;
    }

    private sealed class DifferenceSummaryBuilder(string sectionLabel)
    {
        internal string SectionLabel { get; } = sectionLabel;

        internal int AcceptedCount { get; set; }

        internal int ReviewCount { get; set; }

        internal bool IsAccepted => ReviewCount == 0;
    }

    private readonly record struct OutputDifferenceProjectionItem(
        string Classification, string SectionLabel, ReportHexDiffRangeDescriptor Range);
}
