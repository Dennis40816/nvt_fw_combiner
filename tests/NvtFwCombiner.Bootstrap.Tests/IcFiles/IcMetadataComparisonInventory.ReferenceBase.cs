// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcMetadataComparisonInventory
{
    // Complete structure differences retained from the merge base, independently of consumed-set pins.
    internal static string[] ExpectedCompleteReferenceBase(int key)
    {
        return key switch
        {
            13 => ExpectedCompleteReferenceBase13(),
            14 => ExpectedCompleteReferenceBase14(),
            16 => ExpectedCompleteReferenceBase16(),
            _ => throw new ArgumentOutOfRangeException(nameof(key)),
        };
    }

    private static string[] ExpectedCompleteReferenceBase16()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Error[tp-b-svn]: RegionOutsideParent:at.within",
            "Error[type-ab-tpb-tp-flash-header]: RegionOutsideParent:at.within",
            "Error[version-info]: MissingField:at.within",
            "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-b-svn]: <present> != <absent>",
            "Structures[type-ab-tpa-tp-flash-header].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[type-ab-tpb-tp-flash-header]: <present> != <absent>",
        ];
    }

    private static string[] ExpectedCompleteReferenceBase13()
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

    private static string[] ExpectedCompleteReferenceBase14()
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
}
