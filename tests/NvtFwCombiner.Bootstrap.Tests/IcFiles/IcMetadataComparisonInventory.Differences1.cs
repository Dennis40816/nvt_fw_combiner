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
            "Error[version-info]: MissingField:at.within",
            "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[tp-b-svn].ArtifactBindingId: tp-b-input != reference-base",
            "Structures[tp-b-svn].Locator.AllowedResultRegionId: tpa-code != tpb-code",
            "Structures[tp-b-svn].Locator.Range.Range.EndExclusive: 28712 != 290856",
            "Structures[tp-b-svn].Locator.Range.Range.Start: 28708 != 290852",
            "Structures[type-ab-tpa-tp-flash-header].ArtifactBindingId: tp-a-input != reference-base",
            "Structures[type-ab-tpb-tp-flash-header].ArtifactBindingId: tp-b-input != reference-base",
            "Structures[type-ab-tpb-tp-flash-header].Locator.AllowedResultRegionId: tpa-code != tpb-code",
            "Structures[type-ab-tpb-tp-flash-header].Locator.Range.Range.EndExclusive: 29184 != 291328",
            "Structures[type-ab-tpb-tp-flash-header].Locator.Range.Range.Start: 28928 != 291072",
        ];
    }
}
