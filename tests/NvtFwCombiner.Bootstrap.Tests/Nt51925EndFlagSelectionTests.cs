using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Checks NT51925 candidate geometry and declared end-flag selection.</summary>
public sealed class Nt51925EndFlagSelectionTests
{
    /// <summary>Try Select Declared Nt51925 End Flag Selects Common Fw Slot.</summary>
    [Theory]
    [InlineData(1, 0, 0, 1)]
    [InlineData(1, 9, 9, 1)]
    [InlineData(2, 0, 0, 2)]
    [InlineData(2, 9, 9, 2)]
    public void TrySelectDeclaredNt51925EndFlagSelectsCommonFwSlot(byte major, byte minor, byte additional, int expectedSlot)
    {
        byte[] image = CreateBase(0x2FFFC, major, minor, additional);
        bool readable = FirmwareConfigMetadataReader.TryReadBackup(image,
            BuiltInFirmwareInspection.ResolveCtrlRamBaseNvtEndFlag(CompositionHostServices.CreateBuiltInFirmwareSource(), "NT51925", image), out FirmwareConfigMetadata metadata, out _);
        Assert.True(readable);
        Assert.True(BuiltInCommonFwSelector.TrySelect("NT51925", readable, metadata.CommonFwVersion,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));
        Assert.Null(issue);
        Assert.Equal(expectedSlot, selection!.TpFlashMap!.EffectiveCommonFwVersion.Major);
    }

    /// <summary>Try Select Marker Outside Declared End Flag Refuses Unreadable Version.</summary>
    [Theory]
    [InlineData(0x1FFC)]
    [InlineData(0x3BFFC)]
    public void TrySelectMarkerOutsideDeclaredEndFlagRefusesUnreadableVersion(int markerStart)
    {
        byte[] image = CreateBase(markerStart, 1, 9, 9);
        bool readable = FirmwareConfigMetadataReader.TryReadBackup(image,
            BuiltInFirmwareInspection.ResolveCtrlRamBaseNvtEndFlag(CompositionHostServices.CreateBuiltInFirmwareSource(), "NT51925", image), out _, out _);
        Assert.False(readable);
        Assert.False(BuiltInCommonFwSelector.TrySelect("NT51925", readable, null,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));
        Assert.Null(selection);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown, issue!.Code);
    }

    /// <summary>Read Backup Extra Marker Outside Declared Range Uses Declared End Flag.</summary>
    [Fact]
    public void ReadBackupExtraMarkerOutsideDeclaredRangeUsesDeclaredEndFlag()
    {
        byte[] image = CreateBase(0x2FFFC, 2, 0, 0);
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x3BFFC));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image,
            BuiltInFirmwareInspection.ResolveCtrlRamBaseNvtEndFlag(CompositionHostServices.CreateBuiltInFirmwareSource(), "NT51925", image), out FirmwareConfigMetadata metadata, out _));
        Assert.Equal("2.0.0", metadata.CommonFwVersion);
    }

    private static byte[] CreateBase(int markerStart, byte major, byte minor, byte additional)
    {
        byte[] image = new byte[0x40000];
        int backupStart = markerStart - 0xFFC;
        image[backupStart + FirmwareConfigLayout.CommonFwMajorVersionOffset] = major;
        image[backupStart + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;
        image[backupStart + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = additional;
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(markerStart));
        return image;
    }
}
