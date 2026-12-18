using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.TestSupport.CanonicalGoldenTestData;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

public sealed partial class MemoryLayoutInputAreaTests
{
    /// <summary>One real Standard input remains one root across the TP overlay and unnamed map head.</summary>
    [Fact]
    public void DisplayTreeKeepsDiscontiguousStandardDpAsOneNamedInputIncludingUnmappedHead()
    {
        System.Text.Json.JsonElement standard = LoadDirectCase(ExperienceIds.StandardMerge, "51951-dp-512k");
        MemoryLayoutSnapshot layout = Project(new("NT51951", ExperienceIds.StandardMerge, "selector-free", "nt51951-standard-merge-512k"),
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["dp-input"] = PathOf(standard, "dp-input"),
                ["tp-input"] = PathOf(standard, "tp-input"),
            });
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        MemoryLayoutNode dp = Assert.Single(roots, static root => root.File == MemoryArtifactKind.Dp);
        Assert.Equal([new ByteRange(0, 0xA000), new ByteRange(0x37000, 0x49000)], dp.Ranges);
        Assert.Equal("dp-input", dp.SourceSlotId);
        Assert.Contains(dp.Children, static child => child.Kind == MemoryLayoutNodeKind.Gap && child.Ranges[0].Start == 0);
        Assert.Equal(new ByteRange(0xA000, 0x2D000), Assert.Single(roots, static root => root.File == MemoryArtifactKind.Tp).Ranges[0]);
        MemoryLayoutDisplayTreeTests.AssertTreeTiles(layout, roots);
    }
}
