using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Tests.FlashMaps;

/// <summary>Creates synthetic maps without firmware or shipped map details.</summary>
internal static class TpFlashMapCatalogTestData
{
    internal static TpFlashMapProfile Profile(
        string icId = "TEST-IC-A",
        string version = "1.0.0",
        string regionId = "test-region",
        TpFlashMapRegionKind kind = TpFlashMapRegionKind.Other,
        TpFlashMapRegionVisibility visibility = TpFlashMapRegionVisibility.Always)
    {
        Assert.True(CommonFirmwareVersion.TryParse(version, out CommonFirmwareVersion effective));
        return new TpFlashMapProfile(icId, "synthetic", 0, 16, [32], "synthetic",
            [new TpFlashMapRegion(regionId, "Synthetic region", kind, new ByteRange(0, 8), visibility)],
            "synthetic", effective);
    }
}
