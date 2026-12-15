using System.Numerics;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Checks the declaration metadata before lowering an IC processor step.</summary>
internal static class CompositionOperationDefinition
{
    internal static void ValidateProcessorDeclaration(
        string operationId,
        BigInteger sequence,
        OverlapPolicy overlapPolicy,
        string reason,
        string processorStageId)
    {
        _ = CanonicalPolicyValueRules.RequireCanonicalId(operationId, nameof(operationId));
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (sequence.Sign < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "Operation sequence cannot be negative.");
        }
        if (!ClosedEnum.IsDefined(overlapPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(overlapPolicy), overlapPolicy, "Unknown overlap policy.");
        }
        _ = CanonicalPolicyValueRules.RequireCanonicalId(processorStageId, nameof(processorStageId));
    }
}
