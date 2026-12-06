// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class FixedLayoutEndFlagMigrationTests
{
    /// <summary>All 29 CtrlRAM maps use the owner-confirmed artifact-local TP read areas.</summary>
    public static TheoryData<string, string, long, long, int> TpReadFamilies()
    {
        TheoryData<string, string, long, long, int> rows = [];
        rows.Add("nt51923-ctrlram-replace", "0.4.1", 0, 0x3C000, 4);
        rows.Add("nt51926-ctrlram-replace", "0.7.1", 0, 0x3C000, 5);
        rows.Add("nt51927-ctrlram-replace", "0.6.1", 0, 0x35000, 6);
        rows.Add("nt51928-ctrlram-replace", "0.4.1", 0, 0x35000, 6);
        rows.Add("nt51950-ctrlram-replace", "0.6.2", 0xA000, 0x37000, 4);
        rows.Add("nt51951-ctrlram-replace", "0.6.2", 0xA000, 0x37000, 4);
        return rows;
    }

    /// <summary>Each map reads a moved valid Backup without changing its physical regions or declared position.</summary>
    [Theory]
    [MemberData(nameof(TpReadFamilies))]
    public void CtrlRamTpReadAreasEnableFallbackWithoutChangingWriteGeometry(
        string familyId, string version, long start, long end, int maps)
    {
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(version);
        FirmwareFamilyResolutionDefinition family = Family(familyId, version);
        FirmwareFamilyResolutionDefinition retained = IcMetadataProjectionComparisonTests.LoadFamily(
            $"{familyId}-candidate/families/{familyId}.json");
        Assert.Equal(maps, family.ImageMaps.Count);
        Assert.All(family.ImageMaps, map =>
        {
            FirmwareNvtEndFlagResolution resolution = family.ResolveNvtEndFlag(map.MapId);
            FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(resolution.EndFlag);
            Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(start, end - start)), flag.TouchRange);
            Assert.Equal(retained.ImageMaps.First(candidate => candidate.MapId == map.MapId).Regions, map.Regions);
            byte[] image = new byte[checked((int)map.CapacityBytes)];
            int found = checked((int)flag.Position.Range.Start - 0x2000);
            int backup = checked(found + (int)FirmwareNvtEndFlag.BackupStartOffsetFromMarker);
            image[backup] = 0x27;
            image[backup + 1] = 0xD8;
            image[backup + 0x17] = 1;
            FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(found));

            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, resolution, out FirmwareConfigMetadata metadata, out int count));
            Assert.True(metadata.UsesNvtEndFlagFallback);
            Assert.Equal(backup, metadata.StructureStart);
            Assert.Equal(1, count);
            Assert.Equal(end - 4, flag.Position.Range.Start);
        });
    }
}
