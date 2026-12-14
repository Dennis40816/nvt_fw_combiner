// Copyright (c) 2026. All rights reserved.

using System.Numerics;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.V2;

/// <summary>Runtime reference-replace admission rules that the V2 compiler and the IC source both apply.</summary>
internal static class V2RuntimeReferenceAdmission
{
    private const string RuntimeReferenceSourceOutOfBounds = "profile.v2.runtime-reference-replace.source-out-of-bounds";

    internal static bool IsEnvelopeLengthValid(long referenceLength, long templateCapacity)
    {
        return referenceLength > templateCapacity;
    }

    internal static void ValidateMappingCoverage(
        int mappingCount, int referencedSourceCount, int sourceBindingCount, List<CompositionIssue> issues)
    {
        if (mappingCount == 0 || referencedSourceCount != sourceBindingCount)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceMappingAdmission.RuntimeReferenceMappingInvalid,
                "Runtime reference-replace compilation requires mappings for every concrete auxiliary source binding.", "mappings"));
        }
    }

    internal static void ValidateProcessorOrder(
        IReadOnlyList<ExplicitMapping> mappings, BigInteger processorSequence, string processorId, List<CompositionIssue> issues)
    {
        if (mappings.Any(mapping => mapping is not null && mapping.Sequence >= processorSequence))
        {
            issues.Add(new CompositionIssue(V2CompositionPlanCompiler.RuntimeReferenceProcessorOrderInvalid,
                "Every runtime reference Replace mapping must run before the profile-owned Legacy Combiner refresh stage.", processorId));
        }
    }

    internal static void ValidateRuntimeReferenceReplaceSourceRange(
        ExplicitMapping mapping, long sourceLength, List<CompositionIssue> issues)
    {
        if (mapping.SourceRange.EndExclusive > sourceLength)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceSourceOutOfBounds,
                "Runtime reference-replace mapping source range escapes its concrete immutable binding.", mapping.MappingId));
        }
    }
}
