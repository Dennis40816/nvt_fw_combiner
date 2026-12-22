// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompositionOperation
{
    private System.Collections.ObjectModel.ReadOnlyCollection<ByteRange>? _exclusiveMergeWriteRanges;

    /// <summary>Ordered slots of an exclusive merge; empty for every other primitive.</summary>
    public IReadOnlyList<ExclusiveMergeSlot> ExclusiveMergeSlots { get; private init; } = [];

    /// <summary>Creates an exclusive merge. Its target envelope is descriptive; write authority is the destination union.</summary>
    public static CompositionOperation ExclusiveMerge(
        string operationId,
        int sequence,
        string targetSpaceId,
        IEnumerable<ExclusiveMergeSlot> slots,
        OverlapPolicy overlapPolicy,
        string reason,
        OperationProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ClosedEnum.ThrowIfUndefined(overlapPolicy, "Unknown exclusive merge overlap policy.");
        ExclusiveMergeSlot[] snapshot = ImmutableReferenceSnapshot.Create(
            slots, "Exclusive merge requires non-null slots.", requireValue: true);
        HashSet<string> slotIds = new(StringComparer.Ordinal);
        foreach (ExclusiveMergeSlot slot in snapshot)
        {
            DomainInvariant.Reject(!slotIds.Add(slot.SlotId),
                $"Exclusive merge slot '{slot.SlotId}' is declared more than once.", nameof(slots));
        }
        ByteRange envelope = ByteRange.FromStartEndExclusive(
            snapshot.Min(static slot => slot.DestinationRange.Start),
            snapshot.Max(static slot => slot.DestinationRange.EndExclusive));
        return new CompositionOperation(operationId, sequence, CompositionOperationKind.ExclusiveMerge,
            null, null, targetSpaceId, envelope, overlapPolicy, null, [], null, null, reason, provenance)
        {
            ExclusiveMergeSlots = Array.AsReadOnly(snapshot),
        };
    }
}
