// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>One content step's declared write at a proven output placement, never an observed byte change.</summary>
public sealed record MemoryLayoutOutputWrite
{
    internal MemoryLayoutOutputWrite(string operationId, FirmwareAddressedRange outputRange,
        string? sourceSlotId, string? sourceSpaceId, ByteRange? sourceRange, string? bankId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        if ((sourceSlotId is not null && sourceRange is null) ||
            (sourceSpaceId is null) != (sourceRange is null) ||
            (sourceRange is { } source && source.Length != outputRange.Range.Length))
        {
            throw new ArgumentException("A copy source requires an address space and a matching byte slice; a bound slot requires that source.", nameof(sourceRange));
        }
        OperationId = operationId;
        OutputRange = outputRange;
        SourceSlotId = sourceSlotId;
        SourceSpaceId = sourceSpaceId;
        SourceRange = sourceRange;
        BankId = bankId;
    }

    /// <summary>Exact content operation identity, joined to <see cref="MemoryLayoutSnapshot.Steps"/>.</summary>
    public string OperationId { get; }
    /// <summary>Placement identity within this exact layout publication; one operation can have several placements.</summary>
    public MemoryLayoutOutputWriteKey Key => new(OperationId, OutputRange, SourceCoordinates);
    /// <summary>Half-open final placement in the snapshot's output address space.</summary>
    public FirmwareAddressedRange OutputRange { get; }
    /// <summary>Bound authoring input slot for an input copy, including an input-cloned work buffer; otherwise null.</summary>
    public string? SourceSlotId { get; }
    /// <summary>Immutable source space, including inline data or the reference of an input-cloned work buffer.</summary>
    public string? SourceSpaceId { get; }
    /// <summary>Corresponding immutable-source slice; null for fills, scalar edits and processors.</summary>
    public ByteRange? SourceRange { get; }
    /// <summary>Half-open immutable-source coordinates; never expressed in the staging or output address space.</summary>
    public FirmwareAddressedRange? SourceCoordinates => SourceRange is { } range
        ? new FirmwareAddressedRange(SourceSpaceId!, range) : null;
    /// <summary>Containing canonical bank locator's identity, or null outside declared bank locators.</summary>
    public string? BankId { get; }
}

/// <summary>Typed join to one declared output write, scoped by the containing snapshot's identity.</summary>
public sealed record MemoryLayoutOutputWriteKey
{
    /// <summary>Creates a key from the exact content operation and its non-empty, addressed output placement.</summary>
    public MemoryLayoutOutputWriteKey(string operationId, FirmwareAddressedRange outputRange, FirmwareAddressedRange? sourceCoordinates = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        ArgumentNullException.ThrowIfNull(outputRange);
        OperationId = operationId;
        OutputRange = outputRange;
        SourceCoordinates = sourceCoordinates;
    }

    /// <summary>Compiler-owned content step identity.</summary>
    public string OperationId { get; }
    /// <summary>Complete declared output placement, not an issue intersection.</summary>
    public FirmwareAddressedRange OutputRange { get; }
    /// <summary>Declared immutable source slice; different slices can be copied to the same output placement.</summary>
    public FirmwareAddressedRange? SourceCoordinates { get; }
}
