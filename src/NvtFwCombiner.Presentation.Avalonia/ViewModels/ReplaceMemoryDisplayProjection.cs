// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Prepares Replace geometry without publishing or changing authoring admission.</summary>
internal static class ReplaceMemoryDisplayProjection
{
    internal static (
        string RangeLabel,
        IReadOnlyList<MemoryMapRowViewModel> Rows,
        IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments) Create(
        PresentationCompositionServices services,
        ActiveSessionSnapshot? acceptedSession,
        ShellTextResources text,
        IEnumerable<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite prerequisite,
        GeneralAuthoringAdmissionResult? admission,
        out ReplaceMemoryDisplayContext context)
    {
        if (acceptedSession?.ExactCapability is null)
        {
            (string RangeLabel, IReadOnlyList<MemoryMapRowViewModel> Rows, IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments) pendingDisplay =
                UiCompositionRunner.GetPendingMemoryDisplay(
                    text, slots, prerequisite, out MemoryLayoutPendingDisplay pending, acceptedSession);
            context = new(Pending: pending);
            return pendingDisplay;
        }

        try
        {
            (string RangeLabel, IReadOnlyList<MemoryMapRowViewModel> Rows, IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments) display =
                UiCompositionRunner.GetMemoryDisplay(services, acceptedSession, text,
                    out _, out MemoryLayoutSnapshot layout, admission);
            context = new(Layout: layout);
            return display;
        }
        catch (MemoryLayoutDisplayProjectionException)
        {
            // Display failure has no authority over the accepted Build admission.
            context = new(IsUnavailable: true);
            return (string.Empty, [], []);
        }
    }
}
