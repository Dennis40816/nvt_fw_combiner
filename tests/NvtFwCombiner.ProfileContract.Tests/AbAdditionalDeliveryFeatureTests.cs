// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Checks optional A FlashCode delivery with synthetic geometry.</summary>
public sealed class AbAdditionalDeliveryFeatureTests
{
    /// <summary>Turning the switch off offers no A FlashCode even with complete named-bank geometry.</summary>
    [Fact]
    public void DisabledAdditionalFlashCodeOffersNoDelivery()
    {
        FirmwareRegion bank = new("a-bank", null, FirmwareRegionOwner.Shared, FirmwareRegionKind.Image,
            new ByteRange(0, 0x40), FirmwareWriteConstraint.DeclaredSubregions);

        CompiledAdditionalDelivery[] deliveries = AbAdditionalDeliveryCompiler.Create([bank], 0x80, "a-bank", enabled: false);

        Assert.Empty(deliveries);
    }
}
