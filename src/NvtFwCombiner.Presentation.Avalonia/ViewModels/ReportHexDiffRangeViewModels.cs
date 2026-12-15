using CommunityToolkit.Mvvm.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal readonly record struct ReportHexDiffRangeDescriptor(
    int SourceIndex, long Start, long Length, long ReportedEndExclusive, long ChangedByteCount, bool IsAccepted)
{
    internal long EndExclusive => checked(Start + Length);
}

/// <summary>One report-owned difference range in the compiled output address space.</summary>
internal sealed partial class ReportHexDiffRangeViewModel : ObservableObject
{
    internal ReportHexDiffRangeViewModel(ReportHexDiffRangeDescriptor descriptor, ReportLineViewModel detail,
        string outputSpaceId, ShellLanguage language, OutputDifferenceReplaySegment? replay = null)
    {
        var text = ShellTextResources.For(language);
        Descriptor = descriptor;
        OutputSpaceId = outputSpaceId;
        TraceId = detail.Meta;
        Reason = detail.Reason;
        ChangedSummary = detail.ChangedSummary;
        Status = IsAccepted
            ? text.SelectLanguage("Expected", "預期")
            : text.SelectLanguage("Review required", "待審查");
        Result = IsAccepted
            ? text.SelectLanguage("Accepted by the selected profile.", "所選 profile 已接受此區段。")
            : text.SelectLanguage("Review this range before release.", "請在 release 前審查此區段。");
        string addresses = FormattableString.Invariant($"{OutputSpaceId} 0x{Start:X}-0x{EndExclusive:X}");
        AccessibleRange = text.SelectLanguage($"{addresses} half-open range", $"{addresses} 半開區間");
        AccessibleLabel = string.Join("; ", Status, detail.Title, AccessibleRange, ChangedSummary);
        Replay = replay;
        ReplayCoverage = HasReplay
            ? text.SelectLanguage("The report retains the complete changed range and up to two aligned context rows on each side.", "報告已保留完整變更區段與前後最多各兩列對齊 context，可重現此 viewport。")
            : text.SelectLanguage("This report does not retain complete replay bytes; the byte viewport is unavailable.", "此報告未保留完整 replay bytes；byte viewport 不可用。");
    }

    internal ReportHexDiffRangeDescriptor Descriptor { get; }
    internal OutputDifferenceReplaySegment? Replay { get; }
    public string TraceId { get; }
    public string Reason { get; }
    public string Status { get; }
    public string Result { get; }
    public string ChangedSummary { get; }
    public string OutputSpaceId { get; }
    public long Start => Descriptor.Start;
    public long Length => Descriptor.Length;
    public long EndExclusive => Descriptor.EndExclusive;
    public bool IsAccepted => Descriptor.IsAccepted;
    public bool IsReviewRequired => !IsAccepted;
    public bool HasReplay => Replay is not null;
    public string ReplayCoverage { get; }
    public string AccessibleRange { get; }
    public string DisplayRange => $"[{HexRangeViewModel.FormatAddress(Start)}, {HexRangeViewModel.FormatAddress(EndExclusive)})";
    public string AccessibleLabel { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }
}

internal sealed class ReportHexDiffSource
{
    private readonly MemoizedIndexedReadOnlyList<ReportHexDiffRangeViewModel> _rows;

    internal static ReportHexDiffSource Empty { get; } = new([], "reported-output", null,
        static _ => throw new InvalidOperationException("An empty Hex Diff has no ranges."));

    internal ReportHexDiffSource(IEnumerable<ReportHexDiffRangeDescriptor> descriptors,
        string outputSpaceId, long? reportedSize, Func<int, ReportHexDiffRangeViewModel> rowFactory)
    {
        OutputSpaceId = outputSpaceId;
        List<int> review = [];
        List<int> accepted = [];
        long priorEnd = 0;
        foreach (ReportHexDiffRangeDescriptor range in descriptors.OrderBy(range => range.Start))
        {
            // Only reopened JSON lacks Application-checked ranges. Check it in navigator address order.
            if (reportedSize is long size && (range.Start < priorEnd || range.Length <= 0 ||
                range.ChangedByteCount <= 0 || range.ChangedByteCount > range.Length ||
                range.Start > size || range.Length > size - range.Start || range.ReportedEndExclusive != range.EndExclusive))
            {
                HasValidRanges = false;
            }

            priorEnd = range.ReportedEndExclusive;
            (range.IsAccepted ? accepted : review).Add(range.SourceIndex);
        }

        _rows = new(review.Count + accepted.Count, rowFactory);
        NavigatorRows = new IndexedReadOnlyList<ReportHexDiffRangeViewModel>(_rows, [.. review, .. accepted]);
    }

    internal IReadOnlyList<ReportHexDiffRangeViewModel> NavigatorRows { get; }
    internal string OutputSpaceId { get; }
    internal bool HasValidRanges { get; } = true;
    internal int MaterializedCount => _rows.MaterializedCount;
    internal bool Contains(ReportHexDiffRangeViewModel range)
    {
        // Core keeps the created-row check internal; IList.Contains on a one-row view runs it without creating the row.
        int index = range.Descriptor.SourceIndex;
        return (uint)index < (uint)_rows.Count &&
            ((System.Collections.IList)new IndexedReadOnlyList<ReportHexDiffRangeViewModel>(_rows, [index])).Contains(range);
    }
}
