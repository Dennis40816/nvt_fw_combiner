// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Compiles synthetic delivery geometry through the shared A FlashCode owner.</summary>
public sealed class AbAdditionalDeliveryCompilerTests
{
    /// <summary>An explicit named region retains its complete range and the existing naming contract.</summary>
    [Theory]
    [InlineData(0, 0x40000)]
    [InlineData(0, 0x80000)]
    [InlineData(0x100, 0x40)]
    public void NamedRegionCompilesExistingDelivery(long start, long length)
    {
        FirmwareRegion region = Region("a-bank", start, length);

        CompiledAdditionalDelivery delivery = Assert.Single(
            AbAdditionalDeliveryCompiler.Create([region], start + length, "a-bank"));

        Assert.Equal(region.Range, delivery.SourceRange);
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, delivery.Kind);
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeFileNameTemplate, delivery.FileNameTemplate);
        Assert.Equal<string>(["date", "dp-a", "ic", "tp-a"], delivery.RequiredTokenIds);
    }

    /// <summary>A named bank cannot provide a delivery without opt-in or without the requested region.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("undeclared")]
    public void NamedRegionRequiresExplicitDeclaredRegion(string? namedRegionId)
    {
        FirmwareRegion region = Region("a-bank", 0, 0x40);

        Assert.Empty(AbAdditionalDeliveryCompiler.Create([region], 0x80, namedRegionId));
    }

    /// <summary>A named region cannot exceed the completed output capacity.</summary>
    [Fact]
    public void NamedRegionOutsideOutputIsRefused()
    {
        FirmwareRegion region = Region("a-bank", 0x10, 0x40);

        Assert.Empty(AbAdditionalDeliveryCompiler.Create([region], 0x4F, "a-bank"));
    }

    /// <summary>A declared fill reaches the delivery unchanged, and a fill outside the source range is refused.</summary>
    [Theory]
    [InlineData(0x10, 0x10, true)]
    [InlineData(0x30, 0x10, true)]
    [InlineData(0x3F, 0x02, false)]
    public void DeclaredFillStaysInsideTheDelivery(long start, long length, bool accepted)
    {
        ByteRange fill = new(start, length);

        CompiledAdditionalDelivery[] deliveries =
            AbAdditionalDeliveryCompiler.Create([Region("a-bank", 0, 0x40)], 0x80, "a-bank", fillRange: fill);

        Assert.Equal<ByteRange?>(accepted ? [fill] : [], deliveries.Select(static delivery => delivery.FillRange));
    }

    /// <summary>The original contiguous four-region contract retains its prefix range.</summary>
    [Fact]
    public void PerfectFamilyGeometryRetainsExistingDelivery()
    {
        FirmwareRegion[] regions =
        [
            Region("dp-a-before-cmi", 0, 0x10),
            Region("a-cmi-dp-version", 0x10, 0x10),
            Region("dp-a-after-cmi", 0x20, 0x10),
            Region("tpa-code", 0x30, 0x10),
        ];

        CompiledAdditionalDelivery delivery = Assert.Single(
            AbAdditionalDeliveryCompiler.Create(regions, 0x80, null));

        Assert.Equal(new ByteRange(0, 0x40), delivery.SourceRange);
    }

    /// <summary>The original geometry still refuses a nonzero origin, a gap, or an oversized prefix.</summary>
    [Theory]
    [InlineData(1, 0x30, 0x80)]
    [InlineData(0, 0x31, 0x80)]
    [InlineData(0, 0x30, 0x3F)]
    public void InvalidPerfectFamilyGeometryIsRefused(long start, long tpStart, long capacity)
    {
        FirmwareRegion[] regions =
        [
            Region("dp-a-before-cmi", start, 0x10 - start),
            Region("a-cmi-dp-version", 0x10, 0x10),
            Region("dp-a-after-cmi", 0x20, 0x10),
            Region("tpa-code", tpStart, 0x10),
        ];

        Assert.Empty(AbAdditionalDeliveryCompiler.Create(regions, capacity, null));
    }

    private static FirmwareRegion Region(string id, long start, long length)
    {
        return new FirmwareRegion(id, null, FirmwareRegionOwner.Shared, FirmwareRegionKind.Image,
            new ByteRange(start, length), FirmwareWriteConstraint.DeclaredSubregions);
    }
}
