using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles;

// Compiler adapters supply admitted declaration facts. This owner alone decides
// whether an omitted seed permits an overlay to become a first write.
internal sealed record OmittedCoveringSeed(
    CompositionOperationKind Kind,
    OverlapPolicy Overlap,
    bool IsEarlier,
    bool OmittableSingletonInput,
    bool InactiveBecauseInputAbsent,
    bool SameWholeRegion,
    string TargetSpaceId,
    ByteRange SourceRange,
    ByteRange TargetRange,
    bool AuthorizedWrite)
{
    internal bool PartialCapturedSeed { get; init; }

    internal static CompositionOperation LowerFirstWrite(
        CompositionOperation overlay,
        IReadOnlyCollection<CompositionOperation> operations,
        IEnumerable<OmittedCoveringSeed> seeds)
    {
        return overlay.Kind == CompositionOperationKind.CopyRange &&
            overlay.OverlapPolicy == OverlapPolicy.ReplaceExisting &&
            !operations.Any(prior => prior.Sequence < overlay.Sequence &&
                StringComparer.Ordinal.Equals(prior.TargetSpaceId, overlay.TargetSpaceId) &&
                prior.DeclaredWriteRanges.Any(range => range.Overlaps(overlay.TargetRange))) &&
            seeds.Any(seed => seed.Covers(overlay))
            ? CompositionOperation.CopyRange(
                overlay.OperationId, overlay.Sequence, overlay.SourceSpaceId!, overlay.SourceRange!.Value,
                overlay.TargetSpaceId, overlay.TargetRange, OverlapPolicy.Reject, overlay.Reason, overlay.Provenance)
            : overlay;
    }

    private bool Covers(CompositionOperation overlay)
    {
        return Kind == CompositionOperationKind.CopyRange && Overlap == OverlapPolicy.Reject &&
            IsEarlier && OmittableSingletonInput && (InactiveBecauseInputAbsent || PartialCapturedSeed) && SameWholeRegion &&
            SourceRange == TargetRange && AuthorizedWrite &&
            StringComparer.Ordinal.Equals(TargetSpaceId, overlay.TargetSpaceId) &&
            TargetRange.Contains(overlay.TargetRange);
    }
}
