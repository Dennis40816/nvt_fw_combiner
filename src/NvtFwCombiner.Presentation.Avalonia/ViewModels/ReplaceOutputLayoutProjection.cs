// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Copies one prepared Replace display into the same atomic panel publication used by Merge.</summary>
internal static class ReplaceOutputLayoutProjection
{
    internal static OutputLayoutPublication Create(
        OutputLayoutDisplayContext context, ShellTextResources text, string rangeLabel,
        IEnumerable<MemoryMapRowViewModel> rows,
        IReadOnlyList<MemoryCoverageSegmentViewModel> segments,
        IReadOnlyList<MemoryCoverageSegmentViewModel> overview,
        OutputLayoutBankDisplay? bank,
        IEnumerable<FirmwareSlotViewModel> slots,
        string summary, IssueListModel? issues = null)
    {
        return OutputLayoutPanelModel.CreatePublication(context, text, rangeLabel, rows, segments,
            [.. slots], admission: null, availability: null, issues, summary, MemoryWorkflowDisposition.WillReplace,
            context.Layout?.AuthoringRevision, bank: bank, sharedInputHint: SharedInputHint(segments, text),
            overview: context.Layout is null ? null : overview);
    }

    private static string? SharedInputHint(IReadOnlyList<MemoryCoverageSegmentViewModel> segments, ShellTextResources text)
    {
        // Keep the existing source order, including retained prefixes and technical trace segments.
        IEnumerable<MemoryCoverageSegmentViewModel> ranges = segments
            .Where(static segment => segment.IsPrimaryContent)
            .OrderBy(static segment => segment.RangeStart ?? long.MaxValue)
            .GroupBy(static segment => segment.LogicalCoverageGroupId, StringComparer.Ordinal)
            .SelectMany(static group => group)
            .Concat(segments.Where(static segment => !segment.IsPrimaryContent));
        string sources = string.Join(" / ", ranges
            .Where(static range => range.IsSelectedForWrite && range.SourceSlotId is not null)
            .GroupBy(static range => range.SourceSlotId)
            .Where(static group => group.Select(static range => range.RegionGroup).Distinct().Count() > 1)
            .Select(static group => ShellTextResources.GetMemoryFocusLabel(group.First().CtrlRamRegionRole)).Distinct());
        return sources.Length == 0 ? null : text.FormatMemorySharedInputHint(sources);
    }
}
