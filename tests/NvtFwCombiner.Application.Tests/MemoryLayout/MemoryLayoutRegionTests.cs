using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>Declared geometry retains the existing coverage authority at every depth.</summary>
[Collection(nameof(MemoryLayoutProjectorSerialGroup))]
public sealed class MemoryLayoutRegionTests
{
    /// <summary>Window clipping preserves complete region hierarchy and final source attribution.</summary>
    [Theory]
    [InlineData(CompositionKind.Merge)]
    [InlineData(CompositionKind.Replace)]
    public void DeclaredLevelsRetainDisjointRangesAndExactCoverage(CompositionKind kind)
    {
        FirmwareRegion[] regions = [.. CreateResolvedMap(ExperienceIds.StandardMerge, false, null).ImageMap.Regions,
            new("deep-field", "dp-code-before-anchor", FirmwareRegionOwner.Dp, FirmwareRegionKind.Command,
                new ByteRange(0, 1), FirmwareWriteConstraint.ExplicitRange),
            new("deep-code", "dp-code-before-anchor", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
                new ByteRange(1, 3), FirmwareWriteConstraint.WholeRegion)];
        ProjectionFixture fixture = CreateFixture(kind, customRegions: regions);
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot(kind == CompositionKind.Merge ? "dp-input" : "dp-replacement", AuthoringSlotLifecycle.Verified, Capacity),
            Slot(kind == CompositionKind.Merge ? "tp-input" : "reference-base", AuthoringSlotLifecycle.Verified, Capacity));
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(fixture.Capability, session, fixture.Composition);
        ByteRange[] windows = [new(0, 2), new(5, 2)];
        MemoryLayoutRegion image = Assert.Single(MemoryLayoutProjector.ProjectRegions(layout, windows));
        Assert.Same(layout.CanonicalRegions.Single(region => region.RegionId == "flash-image"), image.Declaration);
        Assert.Equal(windows, image.Ranges);
        MemoryLayoutRegion dp = Assert.Single(image.Children);
        Assert.Equal("dp-code", dp.Declaration.RegionId);
        Assert.Equal(["dp-code-before-anchor", "dp-code-anchor"], dp.Children.Select(region => region.Declaration.RegionId));
        Assert.Equal(windows, dp.Children.SelectMany(region => region.Ranges));
        Assert.Equal(["deep-field", "deep-code"], dp.Children[0].Children.Select(region => region.Declaration.RegionId));
        Assert.Equal(4, image.Ranges.Sum(range => range.Length));
        foreach (MemoryLayoutRegion node in new[] { image, dp }.Concat(dp.Children).Concat(dp.Children[0].Children))
        {
            foreach (MemoryLayoutSegment slice in node.Coverage)
            {
                MemoryLayoutSegment original = Assert.Single(layout.AfterSegments, segment => segment.Range.Contains(slice.Range));
                Assert.Same(original.CanonicalRegion, slice.CanonicalRegion);
                Assert.Same(original.ContentSource, slice.ContentSource);
                Assert.Equal(original.SourceSlotId, slice.SourceSlotId);
                Assert.Equal(original.Disposition, slice.Disposition);
                Assert.Equal(original.ContributingOperations, slice.ContributingOperations);
                Assert.Equal(original.DiagnosticSeverity, slice.DiagnosticSeverity);
                Assert.Equal(original.LogicalCoverageGroupId, slice.LogicalCoverageGroupId);
            }
        }
    }
}
