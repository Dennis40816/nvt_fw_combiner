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
        IEnumerable<MemoryCoverageLogicalItemViewModel> items,
        IReadOnlyList<MemoryCoverageSegmentViewModel> overview,
        OutputLayoutBankDisplay? bank,
        IEnumerable<FirmwareSlotViewModel> slots,
        string summary, IssueListModel? issues = null)
    {
        return OutputLayoutPanelModel.CreatePublication(context, text, rangeLabel, rows, segments,
            [.. slots], admission: null, availability: null, issues, summary, MemoryWorkflowDisposition.WillReplace,
            context.Layout?.AuthoringRevision, bank: bank, sharedInputHint: SharedInputHint(items.SelectMany(static item => item.Ranges)
                .Concat(segments.Where(static segment => !segment.IsPrimaryContent)), text),
            overview: context.Layout is null ? null : overview);
    }

    private static string? SharedInputHint(IEnumerable<MemoryCoverageSegmentViewModel> ranges, ShellTextResources text)
    {
        // Preserve the existing shared-source projection, exposing absence before localization.
        string sources = string.Join(" / ", ranges
            .Where(static range => range.IsSelectedForWrite && range.SourceSlotId is not null)
            .GroupBy(static range => range.SourceSlotId)
            .Where(static group => group.Select(static range => range.RegionGroup).Distinct().Count() > 1)
            .Select(static group => ShellTextResources.GetMemoryFocusLabel(group.First().CtrlRamRegionRole)).Distinct());
        return sources.Length == 0 ? null : text.FormatMemorySharedInputHint(sources);
    }
}
