using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Selection expansion and reset shared by the user clear path.</summary>
internal static class FirmwareSlotSelection
{
    internal static FirmwareSlotViewModel[] Resolve(
        MergePresentationViewModel merge,
        WorkflowInspectionContext context,
        FirmwareSlotViewModel slot)
    {
        bool clearsLinkedPair = context.IsAbMerge && merge.UseSameTpForAbMerge &&
            (merge.MirrorsAbTpSelection(slot.SlotId) ||
                merge.BlocksIndependentAbTpSelection(slot.SlotId));
        return clearsLinkedPair
            ?
            [
                .. merge.AbMergeSlotsByAddressSpace
                    .Where(static pair => pair.Key is
                        CompositionAddressSpaceIds.TpAInput or CompositionAddressSpaceIds.TpBInput)
                    .Select(static pair => pair.Value)
                    .Distinct(),
            ]
            : [slot];
    }

    internal static void Clear(FirmwareSlotViewModel slot)
    {
        slot.FilePath = null;
        slot.SetFirmwareFacts([]);
        slot.ClearInputInspection();
        slot.ClearCurrentInspectionProjection();
    }
}
