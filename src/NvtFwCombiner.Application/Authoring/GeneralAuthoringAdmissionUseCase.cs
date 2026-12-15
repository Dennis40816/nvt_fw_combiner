using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>
/// Sole production use case for General occupancy/resource admission. It owns
/// technical ceilings and consumes only content identities accepted by inspection.
/// </summary>
public static class GeneralAuthoringAdmissionUseCase
{
    /// <summary>Resolves one accepted-stamp draft for a named output capacity.</summary>
    public static GeneralAuthoringAdmissionResult Resolve(
        GeneralMappingDraftState mappingDraft,
        long outputCapacity,
        GeneralTrustedParentResourcePolicy trustedParent)
    {
        ArgumentNullException.ThrowIfNull(mappingDraft);
        ArgumentNullException.ThrowIfNull(trustedParent);
        GeneralInputResource[] resources =
        [
            .. mappingDraft.Rows
                .Where(static row => row.Source.AcceptedFileStamp is not null)
                .Select(static row => new GeneralInputResource(
                    row.MappingId,
                    row.Source.AcceptedFileStamp!.Value.AcceptedLength)),
        ];
        return GeneralAuthoringAdmission.Evaluate(
            mappingDraft,
            OutputCapacities(outputCapacity),
            resources,
            GeneralAuthoringTechnicalLimits.Default,
            trustedParent);
    }

    /// <summary>
    /// Resolves bounded pre-binding lengths for an exact inspection contract;
    /// execution still requires accepted content stamps.
    /// </summary>
    public static GeneralAuthoringAdmissionResult ResolveCandidate(
        GeneralMappingDraftState mappingDraft,
        long outputCapacity,
        GeneralTrustedParentResourcePolicy trustedParent,
        IReadOnlyDictionary<string, long> observedFileLengths)
    {
        ArgumentNullException.ThrowIfNull(mappingDraft);
        ArgumentNullException.ThrowIfNull(trustedParent);
        ArgumentNullException.ThrowIfNull(observedFileLengths);
        GeneralInputResource[] resources =
        [
            .. mappingDraft.Rows
                .Select(row => new GeneralInputResource(
                    row.MappingId,
                    row.Source.AcceptedFileStamp?.AcceptedLength ??
                        observedFileLengths.GetValueOrDefault(row.MappingId))),
        ];
        return GeneralAuthoringAdmission.Evaluate(
            mappingDraft,
            OutputCapacities(outputCapacity),
            resources,
            GeneralAuthoringTechnicalLimits.Default,
            trustedParent);
    }

    private static Dictionary<string, long> OutputCapacities(long outputCapacity)
    {
        return outputCapacity >= 0
            ? new Dictionary<string, long>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.OutputImage] = outputCapacity,
            }
            : throw new ArgumentException(
                "General admission requires named non-negative target capacities.",
                nameof(outputCapacity));
    }

    /// <summary>Creates the current exact-parent resource envelope for one General draft.</summary>
    public static GeneralTrustedParentResourcePolicy CreateTrustedParentPolicy(
        string parentId,
        GeneralMappingDraftState mappingDraft)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentId);
        ArgumentNullException.ThrowIfNull(mappingDraft);
        GeneralResourceLimits technical = GeneralAuthoringTechnicalLimits.Default;
        var limits = new GeneralResourceLimits(
            technical.MaximumMappingCount,
            technical.MaximumTotalWriteBytes,
            technical.MaximumFileBytes,
            technical.MaximumSafeMaterializationBytes,
            mappingDraft.Rows
                .Select(static row => new GeneralSlotLengthLimits(
                    row.MappingId,
                    minimumBytes: 1,
                    maximumBytes: int.MaxValue)));
        return new GeneralTrustedParentResourcePolicy(parentId, limits);
    }
}
