using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable authoring, planning, and report issue codes surfaced by typed clients.</summary>
public static class CompositionPlanningIssueCodes
{
    /// <summary>Unexpected UI-triggered run failure.</summary>
    public const string UiRunFailed = "ui.run.failed";

    /// <summary>Required input slot is missing.</summary>
    public const string InputMissing = "ui.input.missing";

    /// <summary>Input artifact could not be read from disk.</summary>
    public const string InputArtifactReadFailed = "input.artifact.read-failed";

    /// <summary>Customized Merge has no explicit mapping rows.</summary>
    public const string GeneralMergeMappingRequired = "ui.customized-merge.mapping-required";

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

    /// <summary>Customized Merge output capacity exceeds supported in-memory composition limits.</summary>
    public const string GeneralMergeCapacityUnsupported =
        GeneralMergeInitializerIssueCodes.CapacityUnsupported;

    /// <summary>Standard Merge DP Perspective input length is not approved by the profile.</summary>
    public const string StandardMergeDpLengthUnsupported = "standard-merge.dp-length-unsupported";

    /// <summary>The IC turns the custom merge fill byte off, and a byte other than the default was requested.</summary>
    public const string MergeFillDisabled = "merge.fill-byte.disabled";

    /// <summary>DP Replace profile is intentionally pending for the selected IC.</summary>
    public const string ReplaceDpProfilePending = "replace.dp.profile-pending";

    /// <summary>Replace mode is not recognized by the typed workflow router.</summary>
    public const string ReplaceModeUnknown = "replace.mode.unknown";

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

    /// <summary>CtrlRAM Replace postbuild planner did not expose an approved write range.</summary>
    public const string ReplaceCtrlRamPostbuildWriteRangeMissing = "replace.ctrlram.postbuild-write-range-missing";

    /// <summary>CtrlRAM Replace cannot edit TP FW version because the canonical NVT Backup has invalid version metadata.</summary>
    public const string ReplaceCtrlRamFirmwareVersionSourceInvalid = "replace.ctrlram.fw-version-source-invalid";

    /// <summary>CtrlRAM Replace has no unambiguous approved Combiner path from a source FWConfig to the canonical Backup.</summary>
    public const string ReplaceCtrlRamFirmwareVersionPropagationUnavailable = "replace.ctrlram.fw-version-propagation-unavailable";

    /// <summary>CtrlRAM Replace postbuild did not leave one readable canonical TP FW version Backup.</summary>
    public const string ReplaceCtrlRamFirmwareVersionOutputInvalid = "replace.ctrlram.fw-version-output-invalid";

    /// <summary>CtrlRAM Replace postbuild did not propagate the confirmed TP FW version to the canonical Backup.</summary>
    public const string ReplaceCtrlRamFirmwareVersionOutputMismatch = "replace.ctrlram.fw-version-output-mismatch";
}
