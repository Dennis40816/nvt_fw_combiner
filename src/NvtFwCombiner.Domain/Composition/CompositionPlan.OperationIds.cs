// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompositionPlan
{
    /// <summary>Returns this plan with the operation ids chosen by the caller. Bytes, ranges and policies do not change.</summary>
    public CompositionPlan WithOperationIds(Func<CompositionOperation, string> operationId)
    {
        ArgumentNullException.ThrowIfNull(operationId);
        return new CompositionPlan(Initializations, OutputSpaceId, AddressSpaces,
            OrderedOperations.Select(operation => operation.WithOperationId(operationId(operation))));
    }
}
