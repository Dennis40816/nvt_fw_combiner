// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static partial class FirmwareInspectionTestSupport
{
    internal static byte[] CreateCommonFwReference(byte major, byte minor, byte additional)
    {
        byte[] image = new byte[0x40000];
        const int backupStart = 0x3F000;
        image[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = 0x20;
        image[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xDF;
        SetCommonFwVersion(image, backupStart, major, minor, additional);
        ReadOnlySpan<byte> marker = [0x00, (byte)'N', (byte)'V', (byte)'T'];
        marker.CopyTo(image.AsSpan(0x3FFFC));
        return image;
    }

    internal static void SetCommonFwVersion(byte[] image, int structureStart, byte major, byte minor, byte additional)
    {
        image[structureStart + FirmwareConfigLayout.CommonFwMajorVersionOffset] = major;
        image[structureStart + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;
        image[structureStart + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = additional;
    }
}
