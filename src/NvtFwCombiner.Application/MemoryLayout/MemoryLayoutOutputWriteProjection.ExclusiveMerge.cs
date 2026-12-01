// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.MemoryLayout;

internal static partial class MemoryLayoutOutputWriteProjection
{
    private static bool AddExclusiveMergeDeclarations(
        List<MemoryLayoutOutputWrite> writes, CompositionPlan plan, CompositionOperation operation,
        int index, string addressSpaceId, IReadOnlyList<MemoryLayoutBankLocator> banks, ByteRange output)
    {
        // These are declared possible writes, not a claim about which bytes are non-empty.
        foreach (ExclusiveMergeSlot slot in operation.ExclusiveMergeSlots)
        {
            if (!plan.AddressSpaces.Any(space => space.AddressSpaceId == slot.SourceSpaceId &&
                space.Mutability == AddressSpaceMutability.Immutable))
            {
                return false;
            }
            Resolution resolution = FindPlacements(plan, operation.TargetSpaceId, slot.DestinationRange, index + 1);
            if (slot.DestinationRange.Subtract(
                [.. resolution.Placements.Select(static placement => placement.OriginalRange), .. resolution.Consumed]).Count != 0 ||
                resolution.Placements.Any(placement => !output.Contains(placement.OutputRange)))
            {
                return false;
            }
            InputSlice source = new(slot.SlotId, slot.SourceSpaceId, slot.SourceWindow, slot.DestinationRange);
            foreach (Placement placement in resolution.Placements)
            {
                AddWrites(writes, operation, source, placement, addressSpaceId, banks);
            }
        }
        // A viewer key cannot distinguish aliases of the same source coordinates.
        return writes.Select(static write => write.Key).Distinct().Count() == writes.Count;
    }
}
