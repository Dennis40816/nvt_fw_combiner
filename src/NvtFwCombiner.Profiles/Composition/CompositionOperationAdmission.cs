// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.Composition;

internal static class CompositionOperationAdmission
{
    private const string OperationOverlap = "profile.v2.plan.operation-overlap";

    internal static void ValidateOperationOverlaps(
        IReadOnlyList<CompositionOperation> operations,
        List<CompositionIssue> issues)
    {
        List<CompositionOperation> priorWrites = [];
        foreach (CompositionOperation operation in operations.OrderBy(static operation => operation.Sequence).ThenBy(static operation => operation.OperationId, StringComparer.Ordinal))
        {
            string? error = operation.GetProfileOverlapError(priorWrites);
            if (error is not null)
            {
                issues.Add(new CompositionIssue(
                    OperationOverlap,
                    error,
                    operation.OperationId));
                return;
            }

            priorWrites.Add(operation);
        }
    }
}
