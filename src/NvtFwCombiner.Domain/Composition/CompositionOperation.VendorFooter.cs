// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompositionOperation
{
    /// <summary>Data-owned method code and calculator for a footer; absent on other operations.</summary>
    public (byte Code, string Algorithm)? VendorFooterMethod { get; private init; }

    /// <summary>Reads the completed output prefix and writes exactly one appended footer.</summary>
    public static CompositionOperation AppendVendorFooter(
        string operationId, int sequence, string targetSpaceId, long coveredLength,
        byte methodCode, string algorithm, string reason, OperationProvenance? provenance = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(algorithm);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(coveredLength);
        return new CompositionOperation(operationId, sequence, CompositionOperationKind.AppendVendorFooter,
            targetSpaceId, new ByteRange(0, coveredLength), targetSpaceId,
            new ByteRange(coveredLength, VendorFooterBuilder.Length), OverlapPolicy.Reject,
            null, [], null, null, reason, provenance)
        {
            VendorFooterMethod = (methodCode, algorithm),
        };
    }
}
