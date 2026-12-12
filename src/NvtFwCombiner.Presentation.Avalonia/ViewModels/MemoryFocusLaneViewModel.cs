using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>A visual container for one endpoint's continuous run, retaining existing per-item facts.</summary>
internal sealed class MemoryFocusLaneViewModel
{
    internal MemoryFocusLaneViewModel(IReadOnlyList<MemoryCoverageSegmentViewModel> ranges, ShellTextResources text, string title)
    {
        Ranges = ranges;
        Text = text;
        Title = title;
        Start = ranges[0].RangeStart!.Value;
        EndExclusive = ranges[^1].RangeEndExclusive!.Value;
        RangeLabel = OutputLayoutPanelText.AddressRange(Start, EndExclusive);
    }

    public ShellTextResources Text { get; }
    public string Title { get; }
    public string RangeLabel { get; }
    public long Start { get; }
    public long EndExclusive { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> Ranges { get; }

    // The endpoint label does not change the underlying Replace group.
    public string PositionLabel => Ranges[0].RegionGroup is ReplaceRegionGroup.Cascade or ReplaceRegionGroup.Base
        ? Text.SelectLanguage("Diff", "差異") : Title;

    public static IReadOnlyList<MemoryFocusLaneViewModel> Create(
        IEnumerable<MemoryCoverageLogicalItemViewModel> items, ShellTextResources text, bool isSingleIc = false)
    {
        // Single IC binds no Base-group CtrlRAM (the cascade-only DIFF region); its slice stays on the rail as context.
        IEnumerable<MemoryCoverageSegmentViewModel> ranges = items.SelectMany(static item => item.Ranges)
            .Where(range => range.ContentRole == MemoryContentRole.CtrlRam && range.RangeStart.HasValue &&
                !(isSingleIc && range.RegionGroup == ReplaceRegionGroup.Base))
            .OrderBy(static range => range.AddressSpaceId, StringComparer.Ordinal).ThenBy(static range => range.RangeStart);
        return [.. MemoryCoverageBarProjection.AdjacentRuns(ranges, static (previous, next) => previous.RegionGroup == next.RegionGroup)
            .Select(run => new MemoryFocusLaneViewModel(run.AsReadOnly(), text, text.GetReplaceRegionGroupTitle(
                isSingleIc && run[0].RegionGroup == ReplaceRegionGroup.Common ? ReplaceRegionGroup.Master : run[0].RegionGroup)))];
    }
}
