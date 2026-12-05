// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Checks the shared physical governing-region resolution contract.</summary>
public sealed partial class CompiledCompositionTests
{
    /// <summary>The complete half-open range selects its deepest container independent of dictionary order.</summary>
    [Theory]
    [InlineData(1, 2, "child")]
    [InlineData(3, 1, "child")]
    [InlineData(0, 2, "root")]
    [InlineData(0, 4, "root")]
    public void GoverningRegionChainSelectsDeepestCompleteContainer(long start, long length, string terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        FirmwareRegion root = new("root", null, FirmwareRegionOwner.Tp, FirmwareRegionKind.FirmwareConfig,
            new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion child = new("child", "root", FirmwareRegionOwner.Tp, FirmwareRegionKind.FirmwareConfig,
            new ByteRange(1, 3), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion prefix = new("prefix", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Padding,
            new ByteRange(0, 1), FirmwareWriteConstraint.Forbidden);
        FirmwareMapGeometry geometry = new("flash", 4, [root, prefix, child]);
        Dictionary<string, FirmwareRegion> regions = geometry.Regions.ToDictionary(
            static region => region.RegionId, StringComparer.Ordinal);
        Dictionary<string, FirmwareRegion> reversed = regions.Reverse().ToDictionary(
            static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);

        Assert.True(CompiledRegionAccessContract.TryResolveGoverningRegionChain(new ByteRange(start, length), regions,
            out FirmwareRegion[] chain));
        Assert.True(CompiledRegionAccessContract.TryResolveGoverningRegionChain(new ByteRange(start, length), reversed,
            out FirmwareRegion[] reversedChain));

        Assert.Equal(terminal, chain[^1].RegionId);
        Assert.Same(root, chain[0]);
        Assert.Equal(chain, reversedChain);
    }

    /// <summary>A range outside the physical graph has no governing region.</summary>
    [Fact]
    public void GoverningRegionChainRejectsUncoveredRange()
    {
        Dictionary<string, FirmwareRegion> regions = new(StringComparer.Ordinal)
        {
            ["root"] = new("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange),
        };

        Assert.False(CompiledRegionAccessContract.TryResolveGoverningRegionChain(new ByteRange(4, 1), regions,
            out FirmwareRegion[] chain));

        Assert.Empty(chain);
    }

    /// <summary>The public resolver rejects a missing region graph at its boundary.</summary>
    [Fact]
    public void GoverningRegionChainRejectsNullGraph()
    {
        ArgumentNullException refusal = Assert.Throws<ArgumentNullException>(() =>
            CompiledRegionAccessContract.TryResolveGoverningRegionChain(new ByteRange(0, 1), null!, out _));

        Assert.Equal("regions", refusal.ParamName);
    }
}
