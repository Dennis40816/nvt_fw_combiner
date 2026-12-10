// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Typed display preparation; pending, available and unavailable geometry share one lifetime.</summary>
internal sealed record ReplaceMemoryDisplayContext(
    MemoryLayoutSnapshot? Layout = null, MemoryLayoutPendingDisplay? Pending = null, bool IsUnavailable = false,
    MemoryLayoutBankLocator? Viewport = null);

/// <summary>Copies one prepared Replace display into the same atomic panel publication used by Merge.</summary>
internal static class ReplaceOutputLayoutProjection
{
    internal static OutputLayoutPublication Create(
        ReplaceMemoryDisplayContext context, ShellTextResources text, string rangeLabel,
        IEnumerable<MemoryMapRowViewModel> rows,
        IEnumerable<MemoryCoverageSegmentViewModel> coverage,
        IEnumerable<MemoryCoverageSegmentViewModel> overview,
        IEnumerable<MemoryFocusLaneViewModel> focusLanes,
        bool useFocusLayout, OutputLayoutBankDisplay? bank,
        IEnumerable<FirmwareSlotViewModel> slots,
        GeneralAuthoringAdmissionResult? admission,
        CapabilityActionAvailability availability, string summary, IssueListModel? issues = null)
    {
        MemoryMapRowViewModel[] currentRows = [.. rows];
        MemoryCoverageSegmentViewModel[] segments = [.. coverage];
        MemoryCoverageSegmentViewModel[] rail = useFocusLayout
            ? [.. MemoryCoverageBarProjection.CoalesceContent([.. overview], text)] : segments;
        MemoryFocusLaneViewModel[] lanes = useFocusLayout ? [.. focusLanes] : [];
        FirmwareSlotViewModel[] currentSlots = [.. slots];
        IReadOnlyList<MemoryCoverageSegmentViewModel> coverageRows = Array.AsReadOnly([
            .. ReplaceRegionGroupBuilder.CreateLogicalItems(segments, text).SelectMany(static item => item.Ranges),
            .. segments.Where(static segment => !segment.IsPrimaryContent),
        ]);
        OutputLayoutNotice? notice = Notice(context, text, rangeLabel, currentRows);
        if (notice?.Kind != OutputLayoutNoticeKind.Unavailable && admission is { IsAdmitted: false } &&
            !segments.Any(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict))
        {
            var blocker = IssueCardViewModel.FromBuildAvailability(availability, currentSlots, text, false, string.Empty, admission);
            notice = new(OutputLayoutNoticeKind.Blocked, blocker.Subject, blocker.AutomationText);
        }
        IEnumerable<MemoryCoverageSegmentViewModel> rowSegments = useFocusLayout ? coverageRows : segments;
        MemoryCoverageSegmentViewModel[] visibleRows = context.Viewport is not { } viewport ? [.. rowSegments] :
            [.. rowSegments.Where(segment => segment.AddressSpaceId == viewport.AddressSpaceId &&
                segment.RangeStart >= viewport.Range.Start && segment.RangeEndExclusive <= viewport.Range.EndExclusive)];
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

        (string start, string end) = MemoryCoverageBarProjection.OuterAddresses(rail);
        (int slotErrors, long listedErrors) =
            MergeIssuePresentationViewModel.CountInputErrors(currentSlots, issues);
        var panel = new OutputLayoutPanelModel(rail,
            context.Layout is { } layout
                ? FormattableString.Invariant($"{(context.Viewport?.Range.Length ?? layout.Capacity) / 1024d:0.###} KiB")
                : string.Empty,
            rangeLabel, start, end, coverageRows,
            warningCount: currentSlots.Count(static slot => slot.IsInputInspectionWarning),
            errorCount: admission is { Issues.Count: > 0 } ? admission.Issues.Count : slotErrors,
            notice: notice, writeDisposition: MemoryWorkflowDisposition.WillReplace,
            text: text, sharedInputHint: SharedInputHint(lanes, text),
            rowOptions: visibleRows.Where(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict)
                .Select(static segment => new OutputLayoutRowOptions(OutputLayoutRowIdentity.For(segment), OutputLayoutGroupKind.Write)),
            summaryText: summary, bank: notice is null ? bank : null,
            laneLinks: lanes.SelectMany(static lane => lane.Ranges.Select(range =>
                new OutputLayoutLaneLink(OutputLayoutRowIdentity.For(range), lane))),
            rowSegments: visibleRows, contextRows: useFocusLayout ? rail : [],
            blockingInputIssueCount: listedErrors,
            blockedInputListed: MergeIssuePresentationViewModel.ListsBlockedInput(
                context.Pending, currentSlots));
        return new(rangeLabel, Array.AsReadOnly(currentRows), Array.AsReadOnly(segments), coverageRows,
            context.Layout?.AuthoringRevision, panel);
    }

    private static OutputLayoutNotice? Notice(ReplaceMemoryDisplayContext context, ShellTextResources text,
        string rangeLabel, MemoryMapRowViewModel[] rows)
    {
        return context.IsUnavailable
            ? new(OutputLayoutNoticeKind.Unavailable, text.MemoryLayoutUnavailableTitle, text.MemoryLayoutUnavailableDetail)
            : context.Pending is { } pending ? new(
            pending.Readiness == MemoryLayoutReadiness.Blocked ? OutputLayoutNoticeKind.Blocked : OutputLayoutNoticeKind.Waiting,
            rangeLabel, rows.Length > 0 ? rows[0].Detail : string.Empty) : null;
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
