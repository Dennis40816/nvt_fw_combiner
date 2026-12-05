// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static partial class FirmwareInspectionTestSupport
{
    internal static byte[] CreateCommonFwReference(byte major, byte minor, byte additional)
    {
        return CreateCommonFwReference("NT51932", major, minor, additional);
    }

    internal static byte[] CreateCommonFwReference(string icId, byte major, byte minor, byte additional)
    {
        FirmwareNvtEndFlagResolution endFlag = BuiltInFirmwareInspection.ResolveCtrlRamBaseNvtEndFlag(CompositionHostServices.CreateBuiltInFirmwareSource(), icId);
        if (!endFlag.Succeeded)
        {
            throw new InvalidOperationException("The test IC must have a resolved FWConfig locator.");
        }

        byte[] image = new byte[0x40000];
        int markerStart = checked((int)(endFlag.EndFlag?.Position.Range.Start ?? 0x3FFFC));
        int backupStart = checked(markerStart + (int)FirmwareNvtEndFlag.BackupStartOffsetFromMarker);
        image[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = 0x20;
        image[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xDF;
        SetCommonFwVersion(image, backupStart, major, minor, additional);
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(markerStart));
        return image;
    }

    internal static void SetCommonFwVersion(byte[] image, int structureStart, byte major, byte minor, byte additional)
    {
        image[structureStart + FirmwareConfigLayout.CommonFwMajorVersionOffset] = major;
        image[structureStart + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;
        image[structureStart + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = additional;
    }
}
