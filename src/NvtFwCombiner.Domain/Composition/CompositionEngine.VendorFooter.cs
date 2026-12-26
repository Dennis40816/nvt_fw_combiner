// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Domain.Composition;

public static partial class CompositionEngine
{
    /// <summary>Appends one footer to an accepted complete payload without changing its composition plan.</summary>
    public static CompositionExecutionResult FinishVendorFooter(
        CompositionExecutionResult payload, VendorFooterDefinition? footer, string outputSpaceId,
        DateTimeOffset startedAtLocal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (footer is null || payload.Status != CompositionExecutionStatus.Succeeded) { return payload; }
        int length = payload.OutputBytes.Length;
        byte[] output = new byte[checked(length + VendorFooterBuilder.Length)];
        payload.OutputBytes.CopyTo(output);
        CompositionOperation operation = CompositionOperation.AppendVendorFooter(
            "vendor-footer", 0, outputSpaceId, length, footer.Code, footer.Algorithm, "Finish accepted FlashCode.");
        byte[] before = ReadSlice(output, operation.TargetRange);
        CompositionIssue? issue = ApplyVendorFooter(operation, output, startedAtLocal, cancellationToken);
        return issue is not null
            ? CompositionExecutionResult.Failed([.. payload.Issues, issue], payload.CompletedOperationIds)
            : CompositionExecutionResult.FromEngineOutput(output,
                [.. payload.Mutations, CreateMutationRecord(operation, before, Slice(output, operation.TargetRange))], payload.Issues);
    }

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
