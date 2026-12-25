using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    internal void ApplyFirmwareSlotText()
    {
        ApplySlotText(MergeDpSlot, Text.MergeDpCard);
        ApplySlotText(MergeTpSlot, Text.MergeTpCard);
        ApplySlotText(MergeLdcSlot, Text.MergeLdcCard);

        RelocalizeStandardMergeReadiness();
        foreach (CompiledAuthoringInputBinding input in _abMergeBindingsByAddressSpace.Values)
        {
            if (AbMergeSlotsByAddressSpace.TryGetValue(input.AddressSpaceId, out FirmwareSlotViewModel? slot))
            {
                ApplySlotText(slot, Text.GetAbCard(input));
            }
        }
    }

    private void ApplySlotText(FirmwareSlotViewModel slot, MergeCard card)
    {
        slot.ApplyDisplayText(card.Title, card.Description, Text.RequiredLabel, Text.OptionalLabel, Text.NoBinSelectedLabel);
        slot.ApplyExperienceText(Text);
    }
}
