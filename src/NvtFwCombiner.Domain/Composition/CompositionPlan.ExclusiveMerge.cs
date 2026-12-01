// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompositionPlan
{
    private void ValidateExclusiveMerge(CompositionOperation operation)
    {
        foreach (ExclusiveMergeSlot slot in operation.ExclusiveMergeSlots)
        {
            DomainInvariant.Reject(!_addressSpacesById.TryGetValue(slot.SourceSpaceId, out AddressSpace? source),
                $"Exclusive merge slot '{slot.SlotId}' reads undeclared space '{slot.SourceSpaceId}'.", nameof(operation));
            ClosedEnum.ThrowIfUndefined(source.Mutability, "Unknown exclusive merge source mutability.");
            if (!source.Contains(slot.SourceWindow))
            {
                throw new ArgumentOutOfRangeException(nameof(operation),
                    $"Exclusive merge slot '{slot.SlotId}' window is outside source space '{slot.SourceSpaceId}'.");
            }
        }
    }

    private bool ExclusiveMergeReadsMutableWrite(CompositionOperation reader, CompositionOperation writer)
    {
        return reader.ExclusiveMergeSlots.Any(slot =>
            StringComparer.Ordinal.Equals(slot.SourceSpaceId, writer.TargetSpaceId) &&
            _addressSpacesById[slot.SourceSpaceId].Mutability == AddressSpaceMutability.Mutable &&
            OverlapsDependencyWrite(writer, slot.SourceWindow));
    }

    private static bool OverlapsDependencyWrite(CompositionOperation writer, ByteRange read)
    {
        return writer.Kind == CompositionOperationKind.ExclusiveMerge
            ? writer.DeclaredWriteRanges.Any(read.Overlaps)
            : read.Overlaps(writer.TargetRange);
    }
}
