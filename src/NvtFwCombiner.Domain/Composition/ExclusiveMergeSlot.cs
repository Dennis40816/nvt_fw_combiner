// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

/// <summary>One named source window placed in the exclusive merge operation's target space.</summary>
public sealed class ExclusiveMergeSlot
{
    /// <summary>Creates a slot with equal positive source and destination lengths.</summary>
    public ExclusiveMergeSlot(string slotId, string sourceSpaceId, ByteRange sourceWindow, ByteRange destinationRange)
    {
        SlotId = RequiredValue.NotBlank(slotId);
        SourceSpaceId = RequiredValue.NotBlank(sourceSpaceId);
        DomainInvariant.Reject(sourceWindow.Length <= 0 || sourceWindow.Length != destinationRange.Length,
            "Exclusive merge source and destination ranges must have equal positive lengths.", nameof(sourceWindow));
        SourceWindow = sourceWindow;
        DestinationRange = destinationRange;
    }

    /// <summary>Stable slot identity; conflict lists retain declaration order.</summary>
    public string SlotId { get; }

    /// <summary>Declared source address space.</summary>
    public string SourceSpaceId { get; }

    /// <summary>Only this half-open source window may be read.</summary>
    public ByteRange SourceWindow { get; }

    /// <summary>Placement in the operation's named target space, before comparison.</summary>
    public ByteRange DestinationRange { get; }
}
