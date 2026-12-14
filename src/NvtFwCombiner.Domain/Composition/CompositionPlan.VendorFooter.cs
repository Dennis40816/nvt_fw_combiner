// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompositionPlan
{
    private void ValidateVendorFooter(CompositionOperation operation)
    {
        DomainInvariant.Reject(operation != OrderedOperations[^1] ||
            operation.TargetSpaceId != OutputSpaceId ||
            operation.TargetRange.EndExclusive != _addressSpacesById[OutputSpaceId].Length ||
            operation.Sequence <= OrderedOperations.Take(OrderedOperations.Count - 1)
                .Select(static item => item.Sequence).DefaultIfEmpty(-1).Max(),
            "Vendor footer must be the final operation at the end of the output image.", nameof(operation));
    }
}
