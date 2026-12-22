using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Contracts.Reports;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private const int MaximumRenderedHexPreviewBytes = 64;

    private static OutputDifferenceProjection ParseOutputDifferences(
        JsonElement root,
        string reportJson,
        byte[] reportUtf8,
        string outputSpaceId,
        long outputSize,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        if (!root.TryGetProperty(nameof(OutputDifferences), out JsonElement differences) ||
            differences.ValueKind != JsonValueKind.Array)
        {
            return OutputDifferenceProjection.Empty;
        }

        int count = differences.GetArrayLength();
        if (count == 0)
        {
            return OutputDifferenceProjection.Empty;
        }

        JsonValueSlice[] slices = IndexOutputDifferences(reportUtf8, cancellationToken);
        if (slices.Length != count)
        {
            throw new JsonException("OutputDifferences JSON indexing did not preserve every report entry.");
        }

        var items = new OutputDifferenceProjectionItem[count];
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
            items[index] = new OutputDifferenceProjectionItem(
                classification,
                GetOutputDifferenceSectionLabel(difference, classification, language),
                new(index, hasTypedRange ? rangeStart : -1, rangeLength, rangeEndExclusive,
                    GetLong(difference, "ChangedByteCount"), IsAcceptedOutputDifference(difference, classification)));
            index++;
        }

        return CreateOutputDifferenceProjection(
            items,
            index => ParseOutputDifference(reportJson, slices[index], language),
            descriptor => ParseHexDiffRange(reportJson, slices[descriptor.SourceIndex], descriptor, outputSpaceId, outputSize, language),
            outputSize,
            outputSpaceId,
            language,
            cancellationToken);
    }

    internal static OutputDifferenceProjection ProjectOutputDifferences(
        IReadOnlyList<OutputDifferenceSummary> differences,
        string outputSpaceId,
        long outputSize,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        if (differences.Count == 0)
        {
            return OutputDifferenceProjection.Empty;
        }

        var items = new OutputDifferenceProjectionItem[differences.Count];
        for (int index = 0; index < differences.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OutputDifferenceSummary difference = differences[index];
            items[index] = new OutputDifferenceProjectionItem(
                difference.Classification,
                GetOutputDifferenceSectionLabel(difference, language),
                new(index, difference.Range.Start, difference.Range.Length, difference.Range.EndExclusive,
                    difference.ChangedByteCount, IsAcceptedOutputDifference(difference)));
        }

        return CreateOutputDifferenceProjection(
            items,
            index => ProjectOutputDifference(differences[index], language),
            descriptor => ProjectHexDiffRange(differences[descriptor.SourceIndex], descriptor, outputSpaceId, outputSize, language),
            reportedSize: null,
            outputSpaceId,
            language,
            cancellationToken);
    }

    private static OutputDifferenceProjection CreateOutputDifferenceProjection(
        IReadOnlyList<OutputDifferenceProjectionItem> items,
        Func<int, ReportLineViewModel> rowFactory,
        Func<ReportHexDiffRangeDescriptor, ReportHexDiffRangeViewModel> hexDiffRowFactory,
        long? reportedSize,
        string outputSpaceId,
        ShellLanguage language,
        CancellationToken cancellationToken)
    {
        var text = ShellTextResources.For(language);
        var rows = new MemoizedIndexedReadOnlyList<ReportLineViewModel>(items.Count, rowFactory);
        var groupBySection = new Dictionary<string, DifferenceGroupBuilder>(StringComparer.Ordinal);
        var groupOrder = new List<DifferenceGroupBuilder>();
        var summaryBySection = new Dictionary<string, DifferenceSummaryBuilder>(StringComparer.Ordinal);
        var summaryOrder = new List<DifferenceSummaryBuilder>();
        int acceptedCount = 0;
        for (int index = 0; index < items.Count; index++)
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
            new ReportHexDiffSource(items.Select(item => item.Range), outputSpaceId, reportedSize,
                index => hexDiffRowFactory(items[index].Range)));
    }

    private static ReportLineViewModel ParseOutputDifference(
        string reportJson,
        JsonValueSlice slice,
        ShellLanguage language)
    {
        using var document = JsonDocument.Parse(reportJson.AsMemory(slice.CharStart, slice.CharLength));
        return ParseOutputDifference(document.RootElement, language);
    }

    private static ReportLineViewModel ParseOutputDifference(JsonElement difference, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        string classification = GetString(difference, "Classification");
        bool accepted = IsAcceptedOutputDifference(difference, classification);
        string beforeFullHex = GetString(difference, "BeforeHex");
        string afterFullHex = GetString(difference, "AfterHex");
        string beforePreviewHex = GetString(difference, "BeforeHexPreview");
        string afterPreviewHex = GetString(difference, "AfterHexPreview");
        bool hasFullHex = !string.IsNullOrWhiteSpace(beforeFullHex) || !string.IsNullOrWhiteSpace(afterFullHex);
        long previewByteCount = GetLong(difference, "HexPreviewByteCount");
        bool useBeforeFullHex = string.IsNullOrWhiteSpace(beforePreviewHex) && !string.IsNullOrWhiteSpace(beforeFullHex);
        bool useAfterFullHex = string.IsNullOrWhiteSpace(afterPreviewHex) && !string.IsNullOrWhiteSpace(afterFullHex);
        bool usesContractHexPreview = !string.IsNullOrWhiteSpace(beforePreviewHex) ||
            !string.IsNullOrWhiteSpace(afterPreviewHex);
        string beforeHex = useBeforeFullHex ? beforeFullHex : beforePreviewHex;
        string afterHex = useAfterFullHex ? afterFullHex : afterPreviewHex;
        bool hasHex = !string.IsNullOrWhiteSpace(beforeHex) || !string.IsNullOrWhiteSpace(afterHex);
        bool contractHexComplete = GetBool(difference, "IsHexPreviewComplete") ||
            (hasFullHex &&
             (string.IsNullOrWhiteSpace(beforeHex) || useBeforeFullHex) &&
             (string.IsNullOrWhiteSpace(afterHex) || useAfterFullHex));
        int displayLimit = usesContractHexPreview && !contractHexComplete && previewByteCount > 0
            ? (int)Math.Min(previewByteCount, MaximumRenderedHexPreviewBytes)
            : MaximumRenderedHexPreviewBytes;
        FormattedHexPreview beforePreview = FormatBytePreview(beforeHex, displayLimit);
        FormattedHexPreview afterPreview = FormatBytePreview(afterHex, displayLimit);
        bool isHexComplete = contractHexComplete && beforePreview.IsComplete && afterPreview.IsComplete;
        long displayedByteCount = isHexComplete
            ? Math.Max(beforePreview.ByteCount, afterPreview.ByteCount)
            : usesContractHexPreview && previewByteCount > 0
                ? Math.Min(previewByteCount, MaximumRenderedHexPreviewBytes)
                : Math.Max(beforePreview.ByteCount, afterPreview.ByteCount);
        string before = hasHex ? beforePreview.Value : Shorten(GetString(difference, "BeforeSha256"), 16);
        string after = hasHex ? afterPreview.Value : Shorten(GetString(difference, "AfterSha256"), 16);
        string semanticSubjectLabel = GetSemanticString(difference, "SubjectLabel");
        string semanticExplanation = GetSemanticString(difference, "Explanation");
        string? recordedExplanation = difference.TryGetProperty("Explanation", out JsonElement explanation) &&
            explanation.ValueKind == JsonValueKind.String ? explanation.GetString() : null;
        string semanticSubjectId = GetSemanticString(difference, "SubjectId");
        string sectionLabel = GetOutputDifferenceSectionLabel(difference, classification, language);
        string reason = !string.IsNullOrWhiteSpace(semanticExplanation)
            ? semanticExplanation
            : FormatDifferenceReason(classification, recordedExplanation, sectionLabel, language,
                GetRangeOrNull(difference, "Range") ?? string.Empty, GetLong(difference, "ChangedByteCount"));
        string title = !string.IsNullOrWhiteSpace(semanticSubjectLabel)
            ? semanticSubjectLabel
            : GetString(difference, "DifferenceId");
        return new ReportLineViewModel(
            title,
            reason,
            GetString(difference, "DifferenceId"),
            badges:
            [
                new ReportLineBadgeViewModel(accepted ? text.Get("ReportDifferenceExpectedBadge") : text.Get("ReportDifferenceReviewBadge")),
                new ReportLineBadgeViewModel(FormatDifferenceClassification(classification, language)),
            ],
            facts: CreateOutputDifferenceFacts(
                language,
                reason,
                semanticSubjectId,
                GetString(difference, "Evidence")),
            classification: classification,
            isAccepted: accepted,
            range: GetRangeOrNull(difference, "Range") ?? string.Empty,
            changedSummary: FormatChangedBytes(GetLong(difference, "ChangedByteCount"), language),
            reason: reason,
            sectionLabel: sectionLabel,
            beforeLabel: hasHex
                ? FormatByteValueLabel(isBefore: true, isComplete: isHexComplete, displayedByteCount, language)
                : text.Get("ReportDifferenceBeforeHash"),
            beforeValue: before,
            afterLabel: hasHex
                ? FormatByteValueLabel(isBefore: false, isComplete: isHexComplete, displayedByteCount, language)
                : text.Get("ReportDifferenceAfterHash"),
            afterValue: after);
    }

    private static ReportLineViewModel ProjectOutputDifference(
        OutputDifferenceSummary difference,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        bool accepted = IsAcceptedOutputDifference(difference);
        bool hasHex = !string.IsNullOrWhiteSpace(difference.BeforeHexPreview) ||
            !string.IsNullOrWhiteSpace(difference.AfterHexPreview);
        int displayLimit = !difference.IsHexPreviewComplete && difference.HexPreviewByteCount > 0
            ? Math.Min(difference.HexPreviewByteCount, MaximumRenderedHexPreviewBytes)
            : MaximumRenderedHexPreviewBytes;
        FormattedHexPreview beforePreview = FormatBytePreview(difference.BeforeHexPreview, displayLimit);
        FormattedHexPreview afterPreview = FormatBytePreview(difference.AfterHexPreview, displayLimit);
        bool isHexComplete = difference.IsHexPreviewComplete &&
            beforePreview.IsComplete &&
            afterPreview.IsComplete;
        long displayedByteCount = isHexComplete
            ? Math.Max(beforePreview.ByteCount, afterPreview.ByteCount)
            : difference.HexPreviewByteCount > 0
                ? Math.Min(difference.HexPreviewByteCount, MaximumRenderedHexPreviewBytes)
                : Math.Max(beforePreview.ByteCount, afterPreview.ByteCount);
        string sectionLabel = GetOutputDifferenceSectionLabel(difference, language);
        string reason = !string.IsNullOrWhiteSpace(difference.Semantic?.Explanation)
            ? difference.Semantic.Explanation
            : FormatDifferenceReason(difference.Classification, difference.Explanation, sectionLabel, language,
                AuthoringByteRangeCodec.FormatRange(difference.Range), difference.ChangedByteCount);
        string title = !string.IsNullOrWhiteSpace(difference.Semantic?.SubjectLabel)
            ? difference.Semantic.SubjectLabel
            : difference.DifferenceId;
        return new ReportLineViewModel(
            title,
            reason,
            difference.DifferenceId,
            badges:
            [
                new ReportLineBadgeViewModel(accepted ? text.Get("ReportDifferenceExpectedBadge") : text.Get("ReportDifferenceReviewBadge")),
                new ReportLineBadgeViewModel(FormatDifferenceClassification(difference.Classification, language)),
            ],
            facts: CreateOutputDifferenceFacts(
                language,
                reason,
                difference.Semantic?.SubjectId ?? string.Empty,
                difference.Evidence),
            classification: difference.Classification,
            isAccepted: accepted,
            range: AuthoringByteRangeCodec.FormatRange(difference.Range),
            changedSummary: FormatChangedBytes(difference.ChangedByteCount, language),
            reason: reason,
            sectionLabel: sectionLabel,
            beforeLabel: hasHex
                ? FormatByteValueLabel(isBefore: true, isComplete: isHexComplete, displayedByteCount, language)
                : text.Get("ReportDifferenceBeforeHash"),
            beforeValue: hasHex ? beforePreview.Value : Shorten(difference.BeforeSha256, 16),
            afterLabel: hasHex
                ? FormatByteValueLabel(isBefore: false, isComplete: isHexComplete, displayedByteCount, language)
                : text.Get("ReportDifferenceAfterHash"),
            afterValue: hasHex ? afterPreview.Value : Shorten(difference.AfterSha256, 16));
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

    private static string FormatByteValueLabel(
        bool isBefore,
        bool isComplete,
        long previewByteCount,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        if (isComplete)
        {
            return isBefore
                ? text.Get("ReportDifferenceBeforeBytes")
                : text.Get("ReportDifferenceAfterBytes");
        }

        string count = previewByteCount > 0
            ? previewByteCount.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "?";
        return isBefore
            ? text.Format("ReportDifferenceBeforePreview", count)
            : text.Format("ReportDifferenceAfterPreview", count);
    }

    private static string GetOutputDifferenceSectionLabel(
        JsonElement difference,
        string classification,
        ShellLanguage language)
    {
        string semanticParentLabel = GetSemanticString(difference, "ParentLabel");
        if (!string.IsNullOrWhiteSpace(semanticParentLabel))
        {
            return semanticParentLabel;
        }

        string semanticCategoryLabel = GetSemanticString(difference, "CategoryLabel");
        return GetStringOrNull(difference, "SectionLabel") ??
            (!string.IsNullOrWhiteSpace(semanticCategoryLabel)
                ? semanticCategoryLabel
                : FormatDifferenceSectionLabel(classification, language));
    }

    private static string GetOutputDifferenceSectionLabel(
        OutputDifferenceSummary difference,
        ShellLanguage language)
    {
        string? parentLabel = difference.Semantic?.ParentLabel;
        string? categoryLabel = difference.Semantic?.CategoryLabel;
        return !string.IsNullOrWhiteSpace(parentLabel)
            ? parentLabel
            : !string.IsNullOrWhiteSpace(difference.SectionLabel)
                ? difference.SectionLabel
                : !string.IsNullOrWhiteSpace(categoryLabel)
                    ? categoryLabel
                    : FormatDifferenceSectionLabel(difference.Classification, language);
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

    private static bool IsAcceptedOutputDifference(JsonElement difference, string classification)
    {
        return GetBool(difference, "IsAccepted") &&
            !string.Equals(
                classification,
                OutputDifferenceClassifications.Unexpected,
                StringComparison.Ordinal);
    }

    private static bool IsAcceptedOutputDifference(OutputDifferenceSummary difference)
    {
        return difference.IsAccepted &&
            !string.Equals(
                difference.Classification,
                OutputDifferenceClassifications.Unexpected,
                StringComparison.Ordinal);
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
        var text = ShellTextResources.For(language);
        return !string.IsNullOrWhiteSpace(recordedExplanation) && classification != OutputDifferenceClassifications.DeclaredReplacement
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

    private static FormattedHexPreview FormatBytePreview(string hex, int maximumBytes)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return new FormattedHexPreview(string.Empty, 0, IsComplete: true);
        }

        var builder = new StringBuilder(Math.Min(hex.Length, checked(maximumBytes * 3)));
        char? highNibble = null;
        int byteCount = 0;
        foreach (char value in hex)
        {
            if (char.IsWhiteSpace(value))
            {
                continue;
            }

            if (highNibble is null)
            {
                highNibble = char.ToUpperInvariant(value);
                continue;
            }

            if (byteCount >= maximumBytes)
            {
                return new FormattedHexPreview(builder.ToString(), byteCount, IsComplete: false);
            }

            if (builder.Length > 0)
            {
                _ = builder.Append(' ');
            }

            _ = builder.Append(highNibble.Value).Append(char.ToUpperInvariant(value));
            highNibble = null;
            byteCount++;
        }

        if (highNibble is not null)
        {
            if (builder.Length > 0)
            {
                _ = builder.Append(' ');
            }

            _ = builder.Append(highNibble.Value);
        }

        return new FormattedHexPreview(builder.ToString(), byteCount, IsComplete: true);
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

    private readonly record struct FormattedHexPreview(string Value, int ByteCount, bool IsComplete);
}
