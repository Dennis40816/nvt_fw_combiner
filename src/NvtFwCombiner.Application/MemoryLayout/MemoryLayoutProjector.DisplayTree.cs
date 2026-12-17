using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

public static partial class MemoryLayoutProjector
{
    /// <summary>Groups the same file facts by declared bank, each file keeping the regions that fall inside the bank.</summary>
    public static IReadOnlyList<MemoryLayoutNode> ProjectBankDisplayTree(MemoryLayoutSnapshot layout, IReadOnlyList<MemoryLayoutNode> files)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(files);
        return [.. layout.Banks.Select(bank =>
        {
            string id = DisplayId(MemoryLayoutNodeKind.Bank, bank.BankId, layout.AddressSpaceId, bank.Range.Start);
            MemoryLayoutNode[] children = [.. files.Select(file => Clip(file, id) is not { } clipped ? null
                : clipped.Children is [{ Kind: MemoryLayoutNodeKind.Region } only] && only.Ranges.SequenceEqual(clipped.Ranges) ? only
                : clipped).OfType<MemoryLayoutNode>()];
            return DisplayNode(layout, id, MemoryLayoutNodeKind.Bank, [bank.Range], null, null, null, children);

            MemoryLayoutNode? Clip(MemoryLayoutNode node, string parentId)
            {
                ByteRange[] ranges = [.. node.Ranges.Select(range => range.Intersect(bank.Range)).OfType<ByteRange>()];
                string nodeId = parentId + "/" + node.Id;
                return ranges.Length == 0 ? null : DisplayNode(layout, nodeId, node.Kind, ranges, node.File,
                    node.SourceSlotId, node.Declaration, node.Children.Select(child => Clip(child, nodeId)).OfType<MemoryLayoutNode>());
            }
        })];
    }

    /// <summary>Projects two display levels from declared input areas and regions, without changing execution facts.</summary>
    public static IReadOnlyList<MemoryLayoutNode> ProjectDisplayTree(MemoryLayoutSnapshot layout, MemoryLayoutBankLocator? viewport = null,
        GeneralAuthoringAdmissionResult? admission = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var roots = new List<MemoryLayoutNode>();
        foreach (MemoryLayoutInputArea input in layout.InputAreas.Values)
        {
            IReadOnlyList<ByteRange> ranges = MemoryLayoutNode.Merge(input.OutputRanges.Select(static range => range.Range));
            string id = DisplayId(MemoryLayoutNodeKind.Input, input.SourceSlotId, layout.AddressSpaceId, ranges[0].Start);
            roots.Add(DisplayNode(layout, id, MemoryLayoutNodeKind.Input, ranges, input.ArtifactKind,
                input.SourceSlotId, null, ProjectDeclaredChildren(layout, layout.CanonicalRegions, id, ranges, input.ArtifactKind, input.SourceSlotId)));
        }
        if (roots.Count == 0 && layout.WorkflowId == ExperienceIds.GeneralMerge)
        {
            foreach (IGrouping<string, MemoryLayoutOutputWrite> slot in layout.OutputWrites.Values.Where(static write => write.SourceSlotId is not null)
                .GroupBy(static write => write.SourceSlotId!, StringComparer.Ordinal))
            {
                ByteRange[] ranges = UnionDisplayRanges(slot.Select(static write => write.OutputRange.Range));
                MemoryArtifactKind file = GetArtifactKind(slot.First().SourceSpaceId);
                string id = DisplayId(MemoryLayoutNodeKind.Input, slot.Key, layout.AddressSpaceId, ranges[0].Start);
                roots.Add(DisplayNode(layout, id, MemoryLayoutNodeKind.Input, ranges, file, slot.Key, null));
            }
        }
        if (layout.WorkflowId == ExperienceIds.CtrlRamReplace && roots.Count == 0)
        {
            foreach (IGrouping<string?, MemoryLayoutSegment> slot in layout.AfterSegments.Where(static segment =>
                segment.ContentRole == MemoryContentRole.CtrlRam && !segment.IsReferenceContent && segment.ContentSource is not null)
                .GroupBy(static segment => segment.ContentSource!.SourceSlotId, StringComparer.Ordinal))
            {
                IReadOnlyList<ByteRange> ranges = MemoryLayoutNode.Merge(slot.Select(static segment => segment.Range));
                string id = DisplayId(MemoryLayoutNodeKind.Input, slot.Key!, layout.AddressSpaceId, ranges[0].Start);
                MemoryArtifactKind file = slot.First().ContentAttribution;
                MemoryLayoutNode[] children = [.. slot.GroupBy(static segment => segment.BankRegion?.LocalRegion ?? segment.CanonicalRegion)
                    .Select(region => DisplayNode(layout, id + "/" + DisplayId(MemoryLayoutNodeKind.Region,
                        region.Key?.RegionId ?? region.First().RegionId, layout.AddressSpaceId, region.First().Range.Start),
                        MemoryLayoutNodeKind.Region, MemoryLayoutNode.Merge(region.Select(static segment => segment.Range)),
                        file, slot.Key, region.Key)).OrderBy(static child => child.Ranges[0].Start)];
                if (children.Length == 1 && children[0].Ranges.SequenceEqual(ranges)) { children = []; }
                roots.Add(DisplayNode(layout, id, MemoryLayoutNodeKind.Input, ranges, file, slot.Key, null, children));
            }
        }
        if (admission is not null)
        {
            foreach (GeneralMappingDraftRow mapping in admission.Draft.Rows.Where(mapping =>
                admission.Issues.Any(issue => issue.Intersection is not null && issue.MappingIds.Contains(mapping.MappingId))))
            {
                // A rejected edit keeps the accepted session, so an existing node must move to the draft's range.
                int index = roots.FindIndex(root => root.SourceSlotId == mapping.MappingId);
                MemoryLayoutNode node = DisplayNode(layout,
                    index < 0 ? DisplayId(MemoryLayoutNodeKind.Input, mapping.MappingId, layout.AddressSpaceId, mapping.TargetRange.Start) : roots[index].Id,
                    MemoryLayoutNodeKind.Input, [mapping.TargetRange],
                    index < 0 ? MemoryArtifactKind.Other : roots[index].File, mapping.MappingId, null);
                if (index < 0) { roots.Add(node); }
                else if (!roots[index].Ranges.SequenceEqual(node.Ranges)) { roots[index] = node; }
            }
        }
        foreach (ByteRange gap in layout.WorkflowId == ExperienceIds.CtrlRamReplace ? [] : new ByteRange(0, layout.Capacity).Subtract(
            UnionDisplayRanges(roots.SelectMany(static root => root.Ranges))))
        {
            int next = roots.FindIndex(root => root.Ranges[0].Start > gap.Start);
            roots.Insert(next < 0 ? roots.Count : next, DisplayGap(layout, "root", gap, null, null));
        }
        // Input order is published independently of physical order (notably AB's optional LDC).
        return viewport is null ? roots.AsReadOnly() : [.. roots.Select(Crop).OfType<MemoryLayoutNode>()];

        MemoryLayoutNode? Crop(MemoryLayoutNode node)
        {
            ByteRange[] ranges = [.. node.Ranges.Select(range => range.Intersect(viewport!.Range)).OfType<ByteRange>()];
            return ranges.Length == 0 ? null : DisplayNode(layout, node.Id, node.Kind, ranges, node.File, node.SourceSlotId, node.Declaration,
                node.Children.Select(Crop).OfType<MemoryLayoutNode>());
        }
    }

    internal static IReadOnlyList<MemoryLayoutNode> ProjectDeclaredChildren(MemoryLayoutSnapshot layout,
        IReadOnlyList<FirmwareRegion> declarations, string parentId,
        IReadOnlyList<ByteRange> windows, MemoryArtifactKind file, string slot)
    {
        var children = new List<MemoryLayoutNode>();
        Visit(null);
        if (children.Count == 0) { return []; }
        foreach (ByteRange gap in windows.SelectMany(window => window.Subtract([.. children.SelectMany(static child => child.Ranges)])))
        {
            children.Add(DisplayGap(layout, parentId, gap, file, slot));
        }
        return [.. children.OrderBy(static child => child.Ranges[0].Start)];

        void Visit(string? parent)
        {
            foreach (FirmwareRegion region in declarations.Where(region => region.ParentRegionId == parent)
                .OrderBy(static region => region.Range.Start).ThenByDescending(static region => region.Range.Length)
                .ThenBy(static region => region.RegionId, StringComparer.Ordinal))
            {
                IReadOnlyList<ByteRange> clipped = MemoryLayoutNode.Merge(windows.Select(window => window.Intersect(region.Range)).OfType<ByteRange>());
                if (clipped.Count == 0) { continue; }
                if (region.Kind == FirmwareRegionKind.Unmapped || clipped.SequenceEqual(windows) ||
                    (layout.Banks.Any(bank => bank.Range == region.Range) && declarations.Any(candidate =>
                        candidate.Kind is not (FirmwareRegionKind.Image or FirmwareRegionKind.Unmapped) &&
                        region.Range.Contains(candidate.Range) && windows.Any(window => window.Overlaps(candidate.Range)))))
                {
                    Visit(region.RegionId);
                    continue;
                }
                ByteRange[] occupied = [.. children.SelectMany(static child => child.Ranges)];
                IReadOnlyList<ByteRange> ranges = MemoryLayoutNode.Merge(clipped.SelectMany(range => range.Subtract(occupied)));
                if (ranges.Count == 0) { continue; }
                children.Add(DisplayNode(layout, parentId + "/" + DisplayId(MemoryLayoutNodeKind.Region,
                    region.RegionId, layout.AddressSpaceId, ranges[0].Start), MemoryLayoutNodeKind.Region, ranges, file, slot, region));
            }
        }
    }

    private static MemoryLayoutNode DisplayGap(MemoryLayoutSnapshot layout, string parentId, ByteRange range,
        MemoryArtifactKind? file, string? slot)
    {
        return DisplayNode(layout, parentId + "/" + DisplayId(MemoryLayoutNodeKind.Gap, "", layout.AddressSpaceId, range.Start),
            MemoryLayoutNodeKind.Gap, [range], file, slot, null);
    }

    private static string DisplayId(MemoryLayoutNodeKind kind, string identity, string space, long start)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{kind}:{identity.Length}:{identity}:{space.Length}:{space}:{start:X}");
    }

    private static MemoryLayoutNode DisplayNode(MemoryLayoutSnapshot layout, string id, MemoryLayoutNodeKind kind,
        IReadOnlyList<ByteRange> ranges, MemoryArtifactKind? file, string? slot, FirmwareRegion? declaration,
        IEnumerable<MemoryLayoutNode>? children = null)
    {
        MemoryLayoutNode[] publishedChildren = [.. children ?? []];
        return new(id, kind, layout.AddressSpaceId, ranges, file, slot, declaration,
            layout.Banks.FirstOrDefault(bank => bank.AddressSpaceId == layout.AddressSpaceId && ranges.All(bank.Range.Contains))?.BankId,
            ranges.SelectMany(range => layout.AfterSegments.Where(segment => segment.Range.Overlaps(range))
                .Select(segment => SliceDisplayCoverage(segment, segment.Range.Intersect(range)!.Value))), publishedChildren,
            layout.EndFlags.Where(flag => flag.OutputRange.AddressSpaceId == layout.AddressSpaceId &&
                ranges.Any(range => range.Contains(flag.OutputRange.Range)) &&
                !publishedChildren.Any(child => child.Ranges.Any(range => range.Contains(flag.OutputRange.Range)))));
    }

    private static ByteRange[] UnionDisplayRanges(IEnumerable<ByteRange> ranges)
    {
        var result = new List<ByteRange>();
        foreach (ByteRange range in ranges.OrderBy(static range => range.Start))
        {
            if (result.Count > 0 && result[^1].EndExclusive >= range.Start)
            {
                result[^1] = ByteRange.FromStartEndExclusive(result[^1].Start, Math.Max(result[^1].EndExclusive, range.EndExclusive));
            }
            else { result.Add(range); }
        }
        return [.. result];
    }

    // Retains the segment's provenance and clips subordinate source coordinates with the output slice.
    private static MemoryLayoutSegment SliceDisplayCoverage(MemoryLayoutSegment segment, ByteRange range)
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
