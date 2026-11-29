// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcMetadataComparisonInventory
{
    private static string[] Expected0()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected1()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected2()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected3()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected4()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected5()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected6()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected7()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Error[version-info]: MissingField:at.within",
        ];
    }

    private static string[] Expected16()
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
}
