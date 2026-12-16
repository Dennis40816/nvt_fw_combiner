using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>A declared region clipped to display windows, with exact final coverage kept separately.</summary>
public sealed record MemoryLayoutRegion(
    FirmwareRegion Declaration,
    MemoryContentRole ContentRole,
    IReadOnlyList<ByteRange> Ranges,
    IReadOnlyList<MemoryLayoutSegment> Coverage,
    IReadOnlyList<MemoryLayoutRegion> Children);

public static partial class MemoryLayoutProjector
{
    /// <summary>Publishes every declared level within disjoint output windows; never changes execution coverage.</summary>
    public static IReadOnlyList<MemoryLayoutRegion> ProjectRegions(
        MemoryLayoutSnapshot layout, IReadOnlyList<ByteRange> windows, string? parentRegionId = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(windows);
        return Children(parentRegionId);

        IReadOnlyList<MemoryLayoutRegion> Children(string? parent)
        {
            var nodes = new List<MemoryLayoutRegion>();
            foreach (FirmwareRegion region in layout.CanonicalRegions.Where(region => region.ParentRegionId == parent)
                .OrderBy(static region => region.Range.Start).ThenBy(static region => region.RegionId, StringComparer.Ordinal))
            {
                ByteRange[] ranges = [.. windows.Select(window => window.Intersect(region.Range))
                    .OfType<ByteRange>().OrderBy(static range => range.Start)];
                if (ranges.Length == 0) { continue; }
                MemoryLayoutSegment[] coverage = [.. ranges.SelectMany(range => layout.AfterSegments
                    .Where(segment => segment.Range.Overlaps(range))
                    .Select(segment => Slice(segment, segment.Range.Intersect(range)!.Value)))];
                nodes.Add(new(region, ClassifyContent(region), Array.AsReadOnly(ranges), Array.AsReadOnly(coverage), Children(region.RegionId)));
            }
            return nodes.AsReadOnly();
        }
    }

    private static MemoryLayoutSegment Slice(MemoryLayoutSegment segment, ByteRange range)
    {
        return new(segment.SegmentId, segment.AddressSpaceId, range, segment.RegionId, segment.CanonicalRegion,
            segment.ContentRole, segment.Disposition, segment.Endpoint, segment.Bank, segment.ProcessorEffect,
            segment.DiagnosticSeverity, segment.ObservedChange, segment.Selection, segment.Focus,
            segment.SourceSpaceId, segment.SourceSlotId, segment.ContributingOperations,
            segment.PreservationDetails.Where(detail => detail.ResolvedRange.Overlaps(range)).Select(detail =>
            {
                ByteRange kept = detail.ResolvedRange.Intersect(range)!.Value;
                return new MemoryLayoutPreservationDetail(detail.DetailId, detail.BlockIndex, detail.Endpoint,
                    detail.SourceSpaceId, new ByteRange(checked(detail.ArtifactRelativeRange.Start + kept.Start -
                        detail.ResolvedRange.Start), kept.Length), kept);
            }), segment.LogicalCoverageGroupId, segment.RegionGroup, segment.CtrlRamRegionRole,
            segment.ContentSource, segment.BankRegion, segment.InitializationFillByte);
    }
}
