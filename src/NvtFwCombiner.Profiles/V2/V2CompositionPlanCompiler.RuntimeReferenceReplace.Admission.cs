// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    internal static void ValidateRuntimeReferenceReplaceSourceRange(
        ExplicitMapping mapping, long sourceLength, List<CompositionIssue> issues)
    {
        if (mapping.SourceRange.EndExclusive > sourceLength)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceSourceOutOfBounds,
                "Runtime reference-replace mapping source range escapes its concrete immutable binding.", mapping.MappingId));
        }
    }

    internal static CompositionIssue? AbNativeCountMismatch(int countA, int countB)
    {
        return countA is >= 1 and <= 8 && countA == countB ? null
            : new CompositionIssue("input.bank-reference.invalid",
                $"AB native IC count mismatch: A Read {countA}, B Read {countB}; expected equal counts in 1..8.",
                "replace-base");
    }

    internal static (byte A, byte B) ReadAbNativeCounts(FirmwareArtifactPayload reference, long tpStart, long delta)
    {
        return (reference.Bytes[checked((int)(tpStart + 0x2B))],
            reference.Bytes[checked((int)(delta + tpStart + 0x2B))]);
    }
}
