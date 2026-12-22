// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards the complete-value comparison used by IC contract characterization.</summary>
public sealed class IcContractProjectionComparerTests
{
    /// <summary>A neutral graph rejects an overrun using the same Domain graph owner as product maps.</summary>
    [Fact]
    public void NeutralMemoryGeometryRejectsOutOfCapacityRegion()
    {
        _ = Assert.Throws<ArgumentException>(() => new FirmwareMapGeometry("flash", 1, [Region()]));
    }

    private static FirmwareRegion Region()
    {
        return new FirmwareRegion("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
            new ByteRange(0, 2), FirmwareWriteConstraint.ExplicitRange);
    }

}
