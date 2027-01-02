using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable authoring, planning, and report issue codes surfaced by typed clients.</summary>
public static class CompositionPlanningIssueCodes
{
    /// <summary>The saved Event Buffer Format configuration is invalid for the selected scope.</summary>
    public const string AbFormatConfigurationInvalid = "AB_FORMAT_CONFIGURATION_INVALID";

    /// <summary>The selected IC disables the requested AB format feature.</summary>
    public const string AbFormatFeatureDisabled = "AB_FORMAT_FEATURE_DISABLED";

    /// <summary>The selected inputs do not match the declared AB input mode.</summary>
    public const string AbFormatInputInvalid = "AB_FORMAT_INPUT_INVALID";

    /// <summary>No unique AB map matches the selected format and topology.</summary>
    public const string AbFormatMapUnavailable = "AB_FORMAT_MAP_UNAVAILABLE";

    /// <summary>TPA and TPB resolve to different Event Buffer Formats.</summary>
    public const string AbFormatMismatch = "AB_FORMAT_MISMATCH";

    /// <summary>The selected family or IC has no declared AB format policy or variants.</summary>
    public const string AbFormatNotDeclared = "AB_FORMAT_NOT_DECLARED";

    /// <summary>An AB input lacks valid primary FWConfig bound to its exact bytes.</summary>
    public const string AbFormatPrimaryInvalid = "AB_FORMAT_PRIMARY_INVALID";

    /// <summary>The AB profile publication changed during format capture.</summary>
    public const string AbFormatPublicationStale = "AB_FORMAT_PUBLICATION_STALE";

    /// <summary>The compiled output differs from the admitted AB format.</summary>
    public const string AbFormatRouteMismatch = "AB_FORMAT_ROUTE_MISMATCH";

    /// <summary>The detected AB format has no unique current output route.</summary>
    public const string AbFormatRouteUnavailable = "AB_FORMAT_ROUTE_UNAVAILABLE";

    /// <summary>The AB inputs or accepted route must be inspected again.</summary>
    public const string AbFormatSessionStale = "AB_FORMAT_SESSION_STALE";

    /// <summary>The AB inputs require topology admission before format selection.</summary>
    public const string AbFormatTopologyRequired = "AB_FORMAT_TOPOLOGY_REQUIRED";

    /// <summary>The selected IC does not accept an AB topology selector.</summary>
    public const string AbFormatTopologyUnexpected = "AB_FORMAT_TOPOLOGY_UNEXPECTED";

    /// <summary>The AB TP source geometry is invalid.</summary>
    public const string AbTpSourceGeometryInvalid = "AB_TP_SOURCE_GEOMETRY_INVALID";

    /// <summary>The AB TP inputs declare incompatible IC counts.</summary>
    public const string AbTpTopologyMismatch = "AB_TP_TOPOLOGY_MISMATCH";

    /// <summary>The selected AB topology conflicts with the TP inputs.</summary>
    public const string AbTpTopologySelectionMismatch = "AB_TP_TOPOLOGY_SELECTION_MISMATCH";

    /// <summary>Non-TP output regions use the declared fill byte without a DP input.</summary>
    public const string OutputNamingDummyDp = "output-naming.dummy-dp";

    /// <summary>Output filename metadata is unavailable and a placeholder is used.</summary>
    public const string OutputNamingMetadataUnknown = "output-naming.metadata-unknown";

    /// <summary>A vendor footer requires host admission for the IC composition.</summary>
    public const string VendorFooterHostAdmissionRequired = "rule.vendor-footer.host-admission-required";

    /// <summary>Unexpected UI-triggered run failure.</summary>
    public const string UiRunFailed = "ui.run.failed";

    /// <summary>Required input slot is missing.</summary>
    public const string InputMissing = "ui.input.missing";

    /// <summary>Input artifact could not be read from disk.</summary>
    public const string InputArtifactReadFailed = "input.artifact.read-failed";

    /// <summary>Customized Merge source range exceeds the selected source file.</summary>
    public const string GeneralMergeSourceOutOfBounds = "ui.customized-merge.source-out-of-bounds";

    /// <summary>The selected IC is not an admitted Customized Merge logical-output member.</summary>
    public const string GeneralMergeMemberNotAdmitted =
        "customized-merge.v2-candidate.member-not-admitted";

    /// <summary>Customized Merge mapping range text is invalid.</summary>
    public const string GeneralMergeRangeInvalid = "ui.customized-merge.range-invalid";

    /// <summary>Customized Merge output capacity text is invalid.</summary>
    public const string GeneralMergeCapacityInvalid =
        GeneralMergeInitializerIssueCodes.CapacityInvalid;

    /// <summary>Standard Merge DP Perspective input length is not approved by the profile.</summary>
    public const string StandardMergeDpLengthUnsupported = "standard-merge.dp-length-unsupported";

    /// <summary>The IC turns the custom merge fill byte off, and a byte other than the default was requested.</summary>
    public const string MergeFillDisabled = "merge.fill-byte.disabled";

    /// <summary>The selected IC does not expose the requested Replace workflow.</summary>
    public const string ReplaceWorkflowNotSupported = "replace.workflow.not-supported";

    /// <summary>CtrlRAM Replace IC-number selection is unsupported by the selected postbuild profile.</summary>
    public const string ReplaceCtrlRamIcNumberUnsupported = "replace.ctrlram.ic-number-unsupported";

    /// <summary>Selected CtrlRAM IC Number conflicts with the readable FWConfig chip count.</summary>
    public const string ReplaceCtrlRamIcNumberMismatch = "replace.ctrlram.ic-number-mismatch";

    /// <summary>CtrlRAM Replace has no registered postbuild profile for the selected IC.</summary>
    public const string ReplaceCtrlRamPostbuildProfileMissing = "replace.ctrlram.postbuild-profile-missing";

    /// <summary>CtrlRAM Replace could not determine the postbuild category from base firmware metadata.</summary>
    public const string ReplaceCtrlRamPostbuildCategoryUnknown = "replace.ctrlram.postbuild-category-unknown";

    /// <summary>CtrlRAM Replace postbuild category is not supported for the selected base firmware.</summary>
    public const string ReplaceCtrlRamPostbuildCategoryUnsupported = "replace.ctrlram.postbuild-category-unsupported";

    /// <summary>CtrlRAM Replace has no postbuild-mapped CtrlRAM region for the selected IC/number.</summary>
    public const string ReplaceCtrlRamNoMappedRegion = "replace.ctrlram.no-mapped-region";

    /// <summary>CtrlRAM Replace has no selected replacement BIN for mapped regions.</summary>
    public const string ReplaceCtrlRamNoRegionInput = "replace.ctrlram.no-region-input";

    /// <summary>A stale or manually constructed CtrlRAM binding is unavailable for the resolved route.</summary>
    public const string ReplaceCtrlRamSourceUnavailable = "replace.ctrlram.source-unavailable";

    /// <summary>An active DiffDLM record is a uniform dummy placeholder.</summary>
    public const string ReplaceCtrlRamDiffDlmPlaceholder = "ctrlram.diffdlm.placeholder";

    /// <summary>Postbuild did not leave one FWConfig Backup inside the compiled authority.</summary>
    public const string ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid =
        "replace.ctrlram.fwconfig-backup-placement-invalid";

    /// <summary>Postbuild changed inactive masked DiffDLM bytes outside permitted FWConfig Backup envelopes.</summary>
    public const string ReplaceCtrlRamDynamicDiffDlmInactiveMutation =
        "replace.ctrlram.dynamic-diffdlm-inactive-mutation";

    /// <summary>Postbuild placed FWConfig Backup at an unexpected but still authorized address.</summary>
    public const string ReplaceCtrlRamFirmwareConfigBackupPlacementUnexpected =
        "replace.ctrlram.fwconfig-backup-placement-unexpected";

    /// <summary>CtrlRAM Replace cannot edit TP FW version because the canonical NVT Backup has invalid version metadata.</summary>
    public const string ReplaceCtrlRamFirmwareVersionSourceInvalid = "replace.ctrlram.fw-version-source-invalid";

    /// <summary>CtrlRAM Replace has no unambiguous approved Combiner path from a source FWConfig to the canonical Backup.</summary>
    public const string ReplaceCtrlRamFirmwareVersionPropagationUnavailable = "replace.ctrlram.fw-version-propagation-unavailable";

    /// <summary>CtrlRAM Replace postbuild did not leave one readable canonical TP FW version Backup.</summary>
    public const string ReplaceCtrlRamFirmwareVersionOutputInvalid = "replace.ctrlram.fw-version-output-invalid";

    /// <summary>CtrlRAM Replace postbuild did not propagate the confirmed TP FW version to the canonical Backup.</summary>
    public const string ReplaceCtrlRamFirmwareVersionOutputMismatch = "replace.ctrlram.fw-version-output-mismatch";
}
