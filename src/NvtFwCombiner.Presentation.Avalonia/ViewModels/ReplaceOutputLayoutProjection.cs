// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Copies one prepared Replace display into the same atomic panel publication used by Merge.</summary>
internal static class ReplaceOutputLayoutProjection
{
    internal static OutputLayoutPublication Create(
        OutputLayoutDisplayContext context, ShellTextResources text, string rangeLabel,
        IEnumerable<MemoryMapRowViewModel> rows,
        IReadOnlyList<MemoryCoverageSegmentViewModel> segments,
        IEnumerable<MemoryCoverageLogicalItemViewModel> items,
        IReadOnlyList<MemoryCoverageSegmentViewModel> overview,
        IReadOnlyList<MemoryFocusLaneViewModel> focusLanes,
        bool useFocusLayout, OutputLayoutBankDisplay? bank,
        IEnumerable<FirmwareSlotViewModel> slots,
        GeneralAuthoringAdmissionResult? admission,
        CapabilityActionAvailability availability, string summary, IssueListModel? issues = null)
    {
        IReadOnlyList<MemoryCoverageSegmentViewModel> rail = useFocusLayout
            ? MemoryCoverageBarProjection.CoalesceContent(overview, text) : segments;
        IReadOnlyList<MemoryFocusLaneViewModel> lanes = useFocusLayout ? focusLanes : [];
        IReadOnlyList<MemoryCoverageSegmentViewModel> coverageRows = Array.AsReadOnly([
            .. items.SelectMany(static item => item.Ranges),
            .. segments.Where(static segment => !segment.IsPrimaryContent),
        ]);
        IReadOnlyList<MemoryCoverageSegmentViewModel> visibleRows = useFocusLayout ? coverageRows : segments;
        if (context.Viewport is { } viewport)
        {
            visibleRows = [.. visibleRows.Where(segment => segment.IsWithin(viewport))];
        }
        if (useFocusLayout)
        {
            // Overview facts remain reachable even when differently attributed coverage overlaps them.
            // A named section is covered only by a row that will be listed; unmapped space is no section.
            visibleRows = [.. visibleRows, .. rail.Where(region => region.IsPrimaryContent &&
                !visibleRows.Any(row => (region.ContentRole == MemoryContentRole.Unmapped || OutputLayoutPanelModel.IsListed(row)) &&
                    row.AddressSpaceId == region.AddressSpaceId &&
                    row.ContentRole == region.ContentRole && row.RangeStart <= region.RangeStart &&
                    region.RangeEndExclusive <= row.RangeEndExclusive))];
        }

        return OutputLayoutPanelModel.CreatePublication(context, text, rangeLabel, rows, segments, coverageRows,
            [.. slots], admission, availability, issues, summary, MemoryWorkflowDisposition.WillReplace,
            context.Layout?.AuthoringRevision, bank: bank, sharedInputHint: SharedInputHint(lanes, text),
            laneLinks: lanes.SelectMany(static lane => lane.Ranges.Select(range =>
                new OutputLayoutLaneLink(OutputLayoutRowIdentity.For(range), lane))),
            rowSegments: visibleRows, overview: useFocusLayout ? rail : null);
    }

    private static string? SharedInputHint(IEnumerable<MemoryFocusLaneViewModel> lanes, ShellTextResources text)
    {
        // Preserve the existing shared-source projection, exposing absence before localization.
        string sources = string.Join(" / ", lanes.SelectMany(static lane => lane.Ranges)
            .Where(static range => range.IsSelectedForWrite && range.SourceSlotId is not null)
            .GroupBy(static range => range.SourceSlotId)
            .Where(static group => group.Select(static range => range.RegionGroup).Distinct().Count() > 1)
            .Select(static group => ShellTextResources.GetMemoryFocusLabel(group.First().CtrlRamRegionRole)).Distinct());
        return sources.Length == 0 ? null : text.FormatMemorySharedInputHint(sources);
    }
}
