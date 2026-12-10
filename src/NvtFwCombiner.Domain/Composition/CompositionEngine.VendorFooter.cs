// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Domain.Composition;

public static partial class CompositionEngine
{
    private static CompositionIssue? ApplyVendorFooter(
        CompositionOperation operation, byte[] target, DateTimeOffset? startedAtLocal, CancellationToken token)
    {
        if (startedAtLocal is null)
        {
            return new CompositionIssue(CompositionIssueCodes.ExecutionVendorFooterTimestampRequired,
                "Vendor footer requires the captured run time.", operation.OperationId);
        }
        (byte code, string algorithm) = operation.VendorFooterMethod!.Value;
        VendorFooterBuildResult result = VendorFooterBuilder.Build(
            target.AsSpan(0, checked((int)operation.SourceRange!.Value.Length)), code, algorithm,
            startedAtLocal.Value.DateTime);
        if (result.Error is { } error)
        {
            return new CompositionIssue(CompositionIssueCodes.ExecutionVendorFooterFailed,
                $"Vendor footer failed: {error}.", operation.OperationId);
        }
        token.ThrowIfCancellationRequested();
        result.Bytes.CopyTo(target.AsSpan(checked((int)operation.TargetRange.Start), VendorFooterBuilder.Length));
        return null;
    }
}
