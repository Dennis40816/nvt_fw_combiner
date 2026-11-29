// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcMetadataComparisonInventory
{
    private static string[] Expected0()
    {
        return
        [
            "Error[common-fw-version]: MissingFact:projection.domain-structure",
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
        ];
    }

    private static string[] Expected1()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Structures[firmware-config-general-parameters].Definition.Fields[afe-count].SourceName: u8AFE_Num != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-1].SourceName: u8AutoBuildSvnVer1 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-2].SourceName: u8AutoBuildSvnVer2 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-3].SourceName: u8AutoBuildSvnVer3 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-4].SourceName: u8AutoBuildSvnVer4 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[button-count].SourceName: u8ButtonNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[cascade-enable].SourceName: u8CascadeEn != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-additional-version].SourceName: u8CommonFwAdditionalVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-format-version].SourceName: u8CommonFwFormatVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-major-version].SourceName: u8CommonFwMajorVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-minor-version].SourceName: u8CommonFwMinorVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[customer-tuning-version].SourceName: u8CustomerTuningVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[customized-function].SourceName: u8CustomizedFunction != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[display-resolution-x].SourceName: u16LCMResolutionX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[display-resolution-y].SourceName: u16LCMResolutionY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[event-buffer-format-version].SourceName: u8EventBufferFormatVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[event-buffer-high-byte].SourceName: u8EventBufHbyte != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[event-buffer-middle-byte].SourceName: u8EventBufMbyte != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[hardware-sensor-count-x].SourceName: u8HWNumberX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[hardware-sensor-count-y].SourceName: u8HWNumberY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[maximum-buffer-count].SourceName: u8MaxBufferNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[maximum-operable-fingers].SourceName: u8ReportFingerNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[observed-ic-count].SourceName: u8Chip_Num != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[outermost-ic-master-enable].SourceName: u8BC_EN != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[pid].SourceName: u16NovaTekProjectID != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[report-by-command-buffer].SourceName: u8ReportByComBuf != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[report-irq-type].SourceName: u8IRQ_Type != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[sensor-count-x].SourceName: u8AlgNumberX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[sensor-count-y].SourceName: u8AlgNumberY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-firmware-subversion].SourceName: u8FWSubVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-firmware-version-complement].SourceName: u8FWVersionBar != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-firmware-version].SourceName: u8FWVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-resolution-x].SourceName: u16TPResolutionX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-resolution-y].SourceName: u16TPResolutionY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[x-one-dimensional-count].SourceName: u8X1DNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[y-one-dimensional-count].SourceName: u8Y1DNum != <null>",
            "Structures[nt51927-927-tp-flash-header]: <present> != <absent>",
            "Structures[nt51927-type927-tp-flash-header]: <absent> != <present>",
        ];
    }

    private static string[] Expected2()
    {
        return
        [
            "Error[common-fw-version]: MissingFact:projection.domain-structure",
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Structures[nt51923-fwconfig-backup-envelope].Definition.DefinitionId: nt51923-fwconfig-backup-envelope != nt51927-fwconfig-backup-envelope",
        ];
    }

    private static string[] Expected3()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Structures[firmware-config-general-parameters].Definition.Fields[afe-count].SourceName: u8AFE_Num != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-1].SourceName: u8AutoBuildSvnVer1 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-2].SourceName: u8AutoBuildSvnVer2 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-3].SourceName: u8AutoBuildSvnVer3 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[auto-build-svn-byte-4].SourceName: u8AutoBuildSvnVer4 != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[button-count].SourceName: u8ButtonNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[cascade-enable].SourceName: u8CascadeEn != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-additional-version].SourceName: u8CommonFwAdditionalVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-format-version].SourceName: u8CommonFwFormatVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-major-version].SourceName: u8CommonFwMajorVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[common-firmware-minor-version].SourceName: u8CommonFwMinorVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[customer-tuning-version].SourceName: u8CustomerTuningVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[customized-function].SourceName: u8CustomizedFunction != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[display-resolution-x].SourceName: u16LCMResolutionX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[display-resolution-y].SourceName: u16LCMResolutionY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[event-buffer-format-version].SourceName: u8EventBufferFormatVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[event-buffer-high-byte].SourceName: u8EventBufHbyte != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[event-buffer-middle-byte].SourceName: u8EventBufMbyte != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[hardware-sensor-count-x].SourceName: u8HWNumberX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[hardware-sensor-count-y].SourceName: u8HWNumberY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[maximum-buffer-count].SourceName: u8MaxBufferNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[maximum-operable-fingers].SourceName: u8ReportFingerNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[observed-ic-count].SourceName: u8Chip_Num != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[outermost-ic-master-enable].SourceName: u8BC_EN != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[pid].SourceName: u16NovaTekProjectID != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[report-by-command-buffer].SourceName: u8ReportByComBuf != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[report-irq-type].SourceName: u8IRQ_Type != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[sensor-count-x].SourceName: u8AlgNumberX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[sensor-count-y].SourceName: u8AlgNumberY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-firmware-subversion].SourceName: u8FWSubVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-firmware-version-complement].SourceName: u8FWVersionBar != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-firmware-version].SourceName: u8FWVersion != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-resolution-x].SourceName: u16TPResolutionX != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[tp-resolution-y].SourceName: u16TPResolutionY != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[x-one-dimensional-count].SourceName: u8X1DNum != <null>",
            "Structures[firmware-config-general-parameters].Definition.Fields[y-one-dimensional-count].SourceName: u8Y1DNum != <null>",
        ];
    }

    private static string[] Expected4()
    {
        return
        [
            "Error[common-fw-version]: MissingFact:projection.domain-structure",
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Structures[nt51926-fwconfig-backup-envelope].Definition.DefinitionId: nt51926-fwconfig-backup-envelope != nt51925-fwconfig-backup-envelope",
        ];
    }

    private static string[] Expected5()
    {
        return
        [
            "Error[common-fw-version]: MissingFact:projection.domain-structure",
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Structures[nt51926-fwconfig-backup-envelope]: <absent> != <present>",
            "Structures[tp-svn-header-copy]: <absent> != <present>",
        ];
    }

    private static string[] Expected6()
    {
        return
        [
            "Error[common-fw-version]: MissingFact:projection.domain-structure",
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Structures[nt51928-fwconfig-backup-envelope].Definition.DefinitionId: nt51928-fwconfig-backup-envelope != nt51927-fwconfig-backup-envelope",
        ];
    }

    private static string[] Expected7()
    {
        return
        [
            "Error[integrity.header-crc]: MissingFact:integrity.header-crc",
            "Error[tp-a-svn]: MissingField:at.within",
            "Error[tp-b-svn]: MissingField:at.within",
            "Error[type-ab-tpa-tp-flash-header]: MissingField:at.within",
            "Error[type-ab-tpb-tp-flash-header]: MissingField:at.within",
            "Error[version-info]: MissingField:at.within",
            "Structures[tp-a-svn]: <present> != <absent>",
            "Structures[tp-b-svn]: <present> != <absent>",
            "Structures[type-ab-tpa-tp-flash-header]: <present> != <absent>",
            "Structures[type-ab-tpb-tp-flash-header]: <present> != <absent>",
        ];
    }
}
