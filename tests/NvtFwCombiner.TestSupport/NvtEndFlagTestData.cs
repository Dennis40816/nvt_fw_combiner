// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.TestSupport;

/// <summary>Shared synthetic declarations and bytes for moved NVT flag behavior tests.</summary>
public static class NvtEndFlagTestData
{
    /// <summary>Artifact extent, including DP content outside the touch area.</summary>
    public const int Capacity = 0x8000;

    /// <summary>Declared marker position in artifact-local flash coordinates.</summary>
    public const int DeclaredMarker = 0x3FFC;

    /// <summary>Moved marker position, still inside the declared touch area.</summary>
    public const int MovedMarker = 0x2FFC;

    /// <summary>Creates one map with a declared end flag and an optional explicit TP area.</summary>
    public static FirmwareFamilyResolutionDefinition Family(bool withTouchArea = true)
    {
        FirmwareMetadataStructure structure = new("backup", "reference-base", 0x80,
            new FirmwareMarkerRelativeLocator(new FirmwareAddressedRange("flash", new ByteRange(DeclaredMarker, 4)),
                FirmwareNvtEndFlag.MarkerBytes, new FirmwareUniqueMarkerSelection(),
                FirmwareNvtEndFlag.BackupStartOffsetFromMarker, "root"),
            [new FirmwareMetadataField("chip-count", FirmwareNvtEndFlag.BackupChipCountOffset, 1,
                FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian)], []);
        FirmwareMetadataSet set = new("metadata", [structure], ["synthetic"]);
        FirmwareRegion[] regions = withTouchArea
            ? [Root(),
                new FirmwareRegion("dp-prefix", "root", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
                    new ByteRange(0, 0x1000), FirmwareWriteConstraint.Forbidden),
                new FirmwareRegion("tp", "root", FirmwareRegionOwner.Tp, FirmwareRegionKind.Code,
                    new ByteRange(0x1000, 0x3000), FirmwareWriteConstraint.Forbidden),
                new FirmwareRegion("dp-tail", "root", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
                    new ByteRange(0x4000, 0x4000), FirmwareWriteConstraint.Forbidden)]
            : [Root()];
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["NT-SYNTHETIC"], [ExperienceIds.StandardMerge],
                TopologyRequirement.NoTopologyConstraint(), Capacity),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", regions, ["synthetic"])], [set], ["synthetic"]);
        return new FirmwareFamilyResolutionDefinition("synthetic", "1.0.0",
            new string('a', 64), [map], [set]);
    }

    /// <summary>Creates a complete valid Backup ending at one chosen marker.</summary>
    public static byte[] Image(int markerStart = MovedMarker)
    {
        byte[] image = new byte[Capacity];
        WriteBackup(image, markerStart);
        return image;
    }

    /// <summary>Adds a complete valid Backup to an existing synthetic artifact.</summary>
    public static void WriteBackup(byte[] image, int markerStart)
    {
        ArgumentNullException.ThrowIfNull(image);
        int backup = checked(markerStart + (int)FirmwareNvtEndFlag.BackupStartOffsetFromMarker);
        image[backup + FirmwareNvtEndFlag.BackupVersionOffset] = 0x27;
        image[backup + FirmwareNvtEndFlag.BackupVersionBarOffset] = 0xD8;
        image[backup + FirmwareNvtEndFlag.BackupChipCountOffset] = 1;
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(markerStart));
    }

    private static FirmwareRegion Root()
    {
        return new FirmwareRegion("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
            new ByteRange(0, Capacity), FirmwareWriteConstraint.Forbidden);
    }
}
