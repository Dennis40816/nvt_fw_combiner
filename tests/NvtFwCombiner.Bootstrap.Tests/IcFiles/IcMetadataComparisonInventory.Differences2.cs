// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcMetadataComparisonInventory
{
    private static string[] Expected8()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected9()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected10()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Error[version-info]: MissingField:at.within",
        ];
    }

    private static string[] Expected11()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected12()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected13()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Error[tp-b-primary-firmware-config]: RegionOutsideParent:at.within",
            "Error[tp-b-svn]: RegionOutsideParent:at.within",
            "Error[version-info]: MissingField:at.within",
            "Structures[tp-a-fwconfig-backup].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-a-primary-firmware-config].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-b-fwconfig-backup].ArtifactBindingId: tp-b-input != reference-base",
            "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.EndExclusive: 225280 != 487424",
            "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.Start: 225276 != 487420",
            "Structures[tp-b-primary-firmware-config]: <present> != <absent>",
            "Structures[tp-b-svn]: <present> != <absent>",
        ];
    }

    private static string[] Expected14()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Error[tp-b-primary-firmware-config]: RegionOutsideParent:at.within",
            "Error[tp-b-svn]: RegionOutsideParent:at.within",
            "Error[version-info]: MissingField:at.within",
            "Structures[tp-a-fwconfig-backup].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-a-primary-firmware-config].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-b-fwconfig-backup].ArtifactBindingId: tp-b-input != reference-base",
            "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.EndExclusive: 225280 != 749568",
            "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.Start: 225276 != 749564",
            "Structures[tp-b-primary-firmware-config]: <present> != <absent>",
            "Structures[tp-b-svn]: <present> != <absent>",
        ];
    }

    private static string[] Expected15()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }
}
