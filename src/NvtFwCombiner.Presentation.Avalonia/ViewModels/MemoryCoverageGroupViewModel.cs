using System.Collections.ObjectModel;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed class MemoryCoverageGroupViewModel
{
    public MemoryCoverageGroupViewModel(
        string title,
        IEnumerable<MemoryCoverageLogicalItemViewModel> items,
        ReplaceRegionGroup regionGroup)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(items);

        Title = title;
        Items = [.. items];
        RegionGroup = regionGroup;
    }

    /// <summary>Localized label for the published display group.</summary>
    public string Title { get; }

    public ObservableCollection<MemoryCoverageLogicalItemViewModel> Items { get; }

    public ReplaceRegionGroup RegionGroup { get; }
}

internal sealed class MemoryCoverageLogicalItemViewModel
{
    public MemoryCoverageLogicalItemViewModel(
        string displayId,
        IEnumerable<MemoryCoverageSegmentViewModel> ranges,
        ShellTextResources text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayId);
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(text);

        MemoryCoverageSegmentViewModel[] projectedSegments = [.. ranges];
        if (projectedSegments.Length == 0)
        {
            throw new ArgumentException("A logical memory item requires at least one range.", nameof(ranges));
        }

        DisplayId = displayId;
        Segments = Array.AsReadOnly(projectedSegments);
        SourceLabel = MemoryCoverageLogicalItemViewModel.Primary(Segments).LogicalSourceLabel;
        Ranges = [.. MemoryCoverageLogicalItemViewModel.AdjacentRuns(
            Segments.OrderBy(static segment => segment.RangeStart ?? long.MaxValue),
            static (previous, next) => previous.RegionGroup == next.RegionGroup &&
                previous.ContentRole == next.ContentRole && previous.CtrlRamRegionRole == next.CtrlRamRegionRole &&
                !previous.HasPreservationDetails && !next.HasPreservationDetails)
            .Select(parts => ProjectRange(parts, text))];
        long? totalLength = Ranges.All(static range => range.RangeStart.HasValue)
            ? Ranges.Sum(static range => range.RangeEndExclusive!.Value - range.RangeStart!.Value)
            : null;
        RangeSummaryLabel = text.FormatMemoryCoverageRangeSummary(Ranges.Count, totalLength);
        string rangeDetails = string.Join(" ", Ranges.Select(static range => range.AccessibleDetail));
        AccessibleDetail = HasMultipleRanges
            ? $"{SourceLabel}. {RangeSummaryLabel}. {rangeDetails}"
            : $"{SourceLabel}. {rangeDetails}";
    }

    /// <summary>Stable typed projection identity used to prevent duplicate top-level entries.</summary>
    public string DisplayId { get; }

    public string SourceLabel { get; }

    public IReadOnlyList<MemoryCoverageSegmentViewModel> Ranges { get; }

    public MemoryCoverageSegmentViewModel PrimaryRange => Ranges[0];

    public IReadOnlyList<MemoryCoverageSegmentViewModel> Segments { get; }

    public bool UsesKeptPattern => Segments.All(static range => range.UsesKeptPattern);

    public bool IsSelectedForWrite => Segments.Any(static range => range.IsSelectedForWrite);

    public bool HasAttentionDiagnostic => Segments.Any(static range => range.HasAttentionDiagnostic);

    public bool HasMultipleRanges => Ranges.Count > 1;

    public string RangeSummaryLabel { get; }

    public string AccessibleDetail { get; }

    private static MemoryCoverageSegmentViewModel ProjectRange(
        List<MemoryCoverageSegmentViewModel> projected,
        ShellTextResources text)
    {
        if (projected.Count == 1)
        {
            return projected[0];
        }

        MemoryCoverageSegmentViewModel primary = MemoryCoverageLogicalItemViewModel.Primary(projected);
        long start = projected[0].RangeStart!.Value;
        long endExclusive = projected[^1].RangeEndExclusive!.Value;
        bool isPartial = MemoryCoverageLogicalItemViewModel.IsPartialReplacement(projected);
        string detail = isPartial
            ? text.FormatMemoryCoveragePartialReplaceDetail(primary.SourceLabel)
            : string.Join(
                " ",
                projected.Select(static segment => segment.CompactDetail).Distinct(StringComparer.Ordinal));
        string addressRange = OutputLayoutPanelText.AddressRange(start, endExclusive);
        string length = OutputLayoutPanelText.Length(endExclusive - start);
        return new MemoryCoverageSegmentViewModel(
            $"{addressRange} ({length})", primary.SourceLabel, detail, primary.FillRole,
            projected.Sum(static segment => segment.BarWidth),
            disposition: primary.Disposition,
            observedChange: projected.Any(static segment => segment.IsChanged)
                ? MemoryObservedChange.Changed
                : MemoryObservedChange.NotObserved,
            diagnosticSeverity: projected.Max(static segment => segment.DiagnosticSeverity),
            usesBaseFirmwarePattern: projected.All(static segment => segment.UsesKeptPattern),
            regionId: primary.RegionId,
            sourceSlotId: primary.SourceSlotId,
            logicalSourceLabel: primary.LogicalSourceLabel,
            text: text,
            regionGroup: primary.RegionGroup,
            rangeStart: start, rangeEndExclusive: endExclusive, addressRangeLabel: addressRange, lengthLabel: length,
            compactDetail: detail,
            changeLabel: isPartial ? text.GetMemoryCoveragePartialReplaceLabel() : null,
            logicalCoverageGroupId: primary.LogicalCoverageGroupId,
            contentRole: primary.ContentRole,
            ctrlRamRegionRole: primary.CtrlRamRegionRole,
            sourceFieldLabel: primary.SourceFieldLabel,
            displayTitle: primary.DisplayTitle,
            addressSpaceId: primary.AddressSpaceId, displayParts: projected.AsReadOnly());
    }
    /// <summary>Display-only mixed write/kept state, shared by the coverage projection and panel.</summary>
    internal static bool IsPartialReplacement(IReadOnlyList<MemoryCoverageSegmentViewModel> parts)
    {
        return parts.Any(static part => part.IsSelectedForWrite) && parts.Any(static part => part.UsesKeptPattern);
    }

    internal static MemoryCoverageSegmentViewModel Primary(IReadOnlyList<MemoryCoverageSegmentViewModel> parts)
    {
        return parts.FirstOrDefault(static part => part.IsSelectedForWrite) ?? parts[0];
    }

    internal static IEnumerable<List<MemoryCoverageSegmentViewModel>> AdjacentRuns(
        IEnumerable<MemoryCoverageSegmentViewModel> slices,
        Func<MemoryCoverageSegmentViewModel, MemoryCoverageSegmentViewModel, bool> compatible)
    {
        List<MemoryCoverageSegmentViewModel> run = [];
        foreach (MemoryCoverageSegmentViewModel slice in slices)
        {
            if (run.Count > 0 && (!slice.ImmediatelyFollows(run[^1]) || !compatible(run[^1], slice)))
            {
                yield return run;
                run = [];
            }
            run.Add(slice);
        }
        if (run.Count > 0) { yield return run; }
    }
}
