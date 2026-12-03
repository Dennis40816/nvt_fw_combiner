// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    internal static bool IsRuntimeReferenceEnvelopeLengthValid(long referenceLength, long templateCapacity)
    {
        return referenceLength > templateCapacity;
    }

    internal static void ValidateRuntimeReferenceMappingCoverage(
        int mappingCount, int referencedSourceCount, int sourceBindingCount, List<CompositionIssue> issues)
    {
        if (mappingCount == 0 || referencedSourceCount != sourceBindingCount)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceMappingInvalid,
                "Runtime reference-replace compilation requires mappings for every concrete auxiliary source binding.", "mappings"));
        }
    }

    internal static void ValidateRuntimeReferenceProcessorOrder(
        IReadOnlyList<ExplicitMapping> mappings, int processorSequence, string processorId, List<CompositionIssue> issues)
    {
        if (mappings.Any(mapping => mapping is not null && mapping.Sequence >= processorSequence))
        {
            issues.Add(new CompositionIssue(RuntimeReferenceProcessorOrderInvalid,
                "Every runtime reference Replace mapping must run before the profile-owned Legacy Combiner refresh stage.", processorId));
        }
    }
}
