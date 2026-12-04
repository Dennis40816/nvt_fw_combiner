// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcMetadataComparisonInventory
{
    internal static string[] Declared(int key)
    {
        string[] differences = key switch
        {
            13 =>
            [
                .. Expected(13),
                "Structures[tp-a-fwconfig-backup].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-a-primary-firmware-config].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-b-fwconfig-backup].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.EndExclusive: 225280 != 487424",
                "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.Start: 225276 != 487420",
                "Structures[tp-b-primary-firmware-config].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-primary-firmware-config].Locator.AllowedResultRegionId: a-tp-code != b-tp-code",
                "Structures[tp-b-primary-firmware-config].Locator.Range.Range.EndExclusive: 139817 != 401961",
                "Structures[tp-b-primary-firmware-config].Locator.Range.Range.Start: 139776 != 401920",
                "Structures[tp-b-svn].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-svn].Locator.AllowedResultRegionId: a-tp-code != b-tp-code",
                "Structures[tp-b-svn].Locator.Range.Range.EndExclusive: 41000 != 303144",
                "Structures[tp-b-svn].Locator.Range.Range.Start: 40996 != 303140",
            ],
            14 =>
            [
                .. Expected(14),
                "Structures[tp-a-fwconfig-backup].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-a-primary-firmware-config].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-b-fwconfig-backup].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.EndExclusive: 225280 != 749568",
                "Structures[tp-b-fwconfig-backup].Locator.SearchRange.Range.Start: 225276 != 749564",
                "Structures[tp-b-primary-firmware-config].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-primary-firmware-config].Locator.AllowedResultRegionId: a-tp-code != b-tp-code",
                "Structures[tp-b-primary-firmware-config].Locator.Range.Range.EndExclusive: 139817 != 664105",
                "Structures[tp-b-primary-firmware-config].Locator.Range.Range.Start: 139776 != 664064",
                "Structures[tp-b-svn].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-svn].Locator.AllowedResultRegionId: a-tp-code != b-tp-code",
                "Structures[tp-b-svn].Locator.Range.Range.EndExclusive: 41000 != 565288",
                "Structures[tp-b-svn].Locator.Range.Range.Start: 40996 != 565284",
            ],
            16 =>
            [
                .. Expected(16),
                "Structures[tp-a-svn].ArtifactBindingId: tp-a-input != reference-base",
                "Structures[tp-b-svn].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[tp-b-svn].Locator.AllowedResultRegionId: tpa-code != tpb-code",
                "Structures[tp-b-svn].Locator.Range.Range.EndExclusive: 28712 != 290856",
                "Structures[tp-b-svn].Locator.Range.Range.Start: 28708 != 290852",
                "Structures[type-ab-tpb-tp-flash-header].ArtifactBindingId: tp-b-input != reference-base",
                "Structures[type-ab-tpb-tp-flash-header].Locator.AllowedResultRegionId: tpa-code != tpb-code",
                "Structures[type-ab-tpb-tp-flash-header].Locator.Range.Range.EndExclusive: 29184 != 291328",
                "Structures[type-ab-tpb-tp-flash-header].Locator.Range.Range.Start: 28928 != 291072",
            ],
            _ => Expected(key),
        };
        return [.. differences.Order(StringComparer.Ordinal)];
    }
}
