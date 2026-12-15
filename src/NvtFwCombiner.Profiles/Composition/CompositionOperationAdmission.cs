// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.Composition;

internal static class CompositionOperationAdmission
{
    private const string InputSelectionInvalid = "profile.v2.plan.input-selection-invalid";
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

    internal static CompiledComposition MaterializeComposition(CompositionPlan plan, V2CompiledCompositionDetails details,
        bool runtimeExecutable = false)
    {
        ValidateArtifactAdmission(details, runtimeExecutable);
        return runtimeExecutable ? CompiledComposition.CreateV2RuntimeExecutable(plan, details) : CompiledComposition.CreateV2(plan, details);
    }

    private static void ValidateArtifactAdmission(
        V2CompiledCompositionDetails details,
        bool runtimeExecutable)
    {
        if (details.Provenance.Promotion.Stage < CompiledProfilePromotionStage.Compilable)
        {
            throw new ArgumentException(
                "Only compilable v2 profiles may produce a complete composition plan.",
                nameof(details));
        }

        if (runtimeExecutable)
        {
            CompiledOutputNamingRequirement output = details.OutputNamingRequirement;
            if (output.RendererKind is
                CompiledOutputNameRendererKind.NormalFlashCodeV1 or
                CompiledOutputNameRendererKind.TpFirmwareV1)
            {
                CompiledOutputNamingRequirement.ValidateCanonicalIcIdentity(
                    details.Provenance.Context.MemberId,
                    nameof(details));
            }

        }
    }

    internal static CompositionIssue[] UnknownInputSelectionIssues(IReadOnlySet<string> knownSlots,
        IEnumerable<string> requestedSlots)
    {
        return [.. requestedSlots.Where(slotId => !knownSlots.Contains(slotId)).Select(static slotId =>
            new CompositionIssue(InputSelectionInvalid, $"Input selection names unknown slot '{slotId}'.", slotId))];
    }

    internal static string[] SelectApplicableInputSlots(IEnumerable<string> applicable, int minimum, IReadOnlySet<string>? requested)
    {
        return requested is null ? [.. applicable.Take(minimum)] : [.. applicable.Where(requested.Contains)];
    }

    internal static CompositionIssue[] OrderIssues(IEnumerable<CompositionIssue> issues)
    {
        return [.. ImmutableReferenceSnapshot.Create(issues,
                "V2 plan compilation requires either one artifact or one or more issues.")
            .OrderBy(static issue => issue.Code, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Message, StringComparer.Ordinal)
            .ThenBy(static issue => issue.OperationId, StringComparer.Ordinal)];
    }
}
