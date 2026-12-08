// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompositionOperation
{
    internal CompositionOperation WithOperationId(string operationId)
    {
        return StringComparer.Ordinal.Equals(operationId, OperationId)
            ? this
            : new CompositionOperation(operationId, Sequence, Kind, SourceSpaceId, SourceRange, TargetSpaceId, TargetRange,
                OverlapPolicy, FillByte, _patchBytes, ScalarTransform, ExternalProcessorInvocation, Reason, Provenance)
            {
                ExclusiveMergeSlots = ExclusiveMergeSlots,
                VendorFooterMethod = VendorFooterMethod,
            };
    }
}
