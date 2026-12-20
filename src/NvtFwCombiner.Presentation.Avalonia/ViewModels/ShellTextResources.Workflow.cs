// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string FirmwareFactNotProvidedLabel { get; init; }
    public string FirmwareFactNotProvidedDetail { get; init; }
    public string CtrlRamTargetBanksLabel { get; init; }
    public string CtrlRamBothBanksLabel { get; init; }
    public string CtrlRamSharedSourcesDetail { get; init; }

    public string ReviewReplacementInputsTooltip => Get(nameof(ReviewReplacementInputsTooltip));
    public string InputFilesTitle => Get(nameof(InputFilesTitle));
    public string OutputLayoutChangedStateLabel => Get(nameof(OutputLayoutChangedStateLabel));
    public string OutputLayoutKeptStateLabel => Get(nameof(OutputLayoutKeptStateLabel));
    public string GeneralMergeMappingTitle => Get("OutputLabel");
    public string StartLabel => Get(nameof(StartLabel));
    public string EndLabel => Get(nameof(EndLabel));
    public string SourceStartLabel => Get(nameof(SourceStartLabel));
    public string TargetStartLabel => Get(nameof(TargetStartLabel));
    public string LengthLabel => Get(nameof(LengthLabel));
    public string SourceBinLabel => Get(nameof(SourceBinLabel));
    public string OutputLengthLabel => Get(nameof(OutputLengthLabel));
    public string OutputLengthPlaceholder { get; } = "0x...";
    public string OutputFillByteLabel => Get(nameof(OutputFillByteLabel));
    public string OutputFillByteDefaultLabel => Get(nameof(OutputFillByteDefaultLabel));
    public string OutputFillByteEditLabel => Get(nameof(OutputFillByteEditLabel));
    public string OutputFillByteDoneLabel => Get(nameof(OutputFillByteDoneLabel));
    public string OutputFillByteValidation => Get(nameof(OutputFillByteValidation));
    public string OutputFillByteFix => Get(nameof(OutputFillByteFix));
    public string BrowseLabel => Get(nameof(BrowseLabel));
    public string ClearFirmwareSelectionLabel => Get(nameof(ClearFirmwareSelectionLabel));
    public string RequiredLabel => Get(nameof(RequiredLabel));
    public string OptionalLabel => Get(nameof(OptionalLabel));
    public string NoBinSelectedLabel => Get(nameof(NoBinSelectedLabel));
    public string FirmwareSlotCheckingLabel => Get("CheckingLabel");
    public string FirmwareSlotVerifiedLabel => Get("VerifiedLabel");
    public string CtrlRamBaseInspectedLabel => Get(nameof(CtrlRamBaseInspectedLabel));
    public string CtrlRamBaseInspectedDetail => Get(nameof(CtrlRamBaseInspectedDetail));
    public string FirmwareSlotWarningLabel => Get("WarningLabel");
    public string FirmwareSlotErrorLabel => Get("ErrorLabel");
    public string FirmwareSlotNotApplicableLabel => Get("NotApplicableLabel");
    public string FirmwareSlotUnknownValueLabel => Get("UnknownLabel");
    public string FirmwareSlotUnknownFactDetail => Get(nameof(FirmwareSlotUnknownFactDetail));
    public string FirmwareSlotPendingFactDetail => Get(nameof(FirmwareSlotPendingFactDetail));
    public string FirmwareSlotWarningFactDetail => Get(nameof(FirmwareSlotWarningFactDetail));
    public string FirmwareSlotDetailsLabel => Get(nameof(FirmwareSlotDetailsLabel));

    // TP SVN value note (decisions 34 and 40). The owner's tooltip terms stay verbatim in both languages,
    // like the TP Version and PID labels, until the owner decides otherwise; the warnings have owner zh-TW text.
    public string TpSvnFlagsLabel => Get(nameof(TpSvnFlagsLabel));
    public string TpSvnRevisionLabel => Get(nameof(TpSvnRevisionLabel));
    public string TpSvnNoFlagsValue => Get(nameof(TpSvnNoFlagsValue));
    public string TpSvnRevisionNotBcdValue => Get(nameof(TpSvnRevisionNotBcdValue));

    /// <summary>
    /// Byte 0 has bits outside <c>0x80</c>, <c>0x40</c> and <c>0x20</c> (owner text; decision 93: a full stop
    /// between the two sentences).
    /// </summary>
    public string FormatTpSvnUndefinedFlagBitsWarning(byte undefinedBits)
    {
        return FormatInvariant("TpSvnUndefinedFlagBitsWarning", undefinedBits);
    }

    /// <summary>All four TP SVN bytes are zero (owner text; decision 93: a full stop between the two sentences).</summary>
    public string TpSvnNotStampedWarning => Get(nameof(TpSvnNotStampedWarning));
    public string ModeSettingsLabel => Get(nameof(ModeSettingsLabel));

    public string FormatCtrlRamBankView(bool bankB, bool selected)
    {
        string status = selected ? Get("CtrlRamBankWillReplace") : Get("CtrlRamBankPreserved");
        return Format("CtrlRamBankView", bankB ? "B" : "A", status);
    }

    public string MergeDpSlotDescription => Get(nameof(MergeDpSlotDescription));
    public string MergeTpSlotDescription => Get(nameof(MergeTpSlotDescription));
    public string MergeLdcSlotDescription => Get(nameof(MergeLdcSlotDescription));
    public string DpReplacementBinTitle => Get(nameof(DpReplacementBinTitle));
    public string RemoveMappingTooltip => Get(nameof(RemoveMappingTooltip));
    public string HexEditorSaveAsLabel => Get(nameof(HexEditorSaveAsLabel));
    public string HexEditorSaveConfirmationTitle => Get(nameof(HexEditorSaveConfirmationTitle));
    public string HexEditorSaveConfirmationDetail => Get(nameof(HexEditorSaveConfirmationDetail));
    public string HexEditorSaveConfirmationActionLabel => Get(nameof(HexEditorSaveConfirmationActionLabel));
    public string GeneralMergeMappingDetail => Get(nameof(GeneralMergeMappingDetail));
    public string GeneralMergeMappingsDetail => Get(nameof(GeneralMergeMappingsDetail));
    public string OpenRule => Get(nameof(OpenRule));
    public string SaveRule => Get(nameof(SaveRule));
    public string RuleReplacePrompt => Get(nameof(RuleReplacePrompt));
    public string RuleRangesRequired => Get(nameof(RuleRangesRequired));
    public string RuleCancelLabel => Get("CancelLabel");
    public string RuleSaveLabel => Get("ScriptSave");
    public string CtrlRamInputFilesDetail => Get(nameof(CtrlRamInputFilesDetail));
    public string CtrlRamFirmwareVersionTitle => Get(nameof(CtrlRamFirmwareVersionTitle));
    public string CtrlRamFirmwareVersionDetail => Get(nameof(CtrlRamFirmwareVersionDetail));
    public string CtrlRamFirmwareVersionKeepLabel => Get(nameof(CtrlRamFirmwareVersionKeepLabel));
    public string CtrlRamFirmwareVersionEditLabel => Get(nameof(CtrlRamFirmwareVersionEditLabel));
    public string CtrlRamFirmwareVersionByteLabel => Get(nameof(CtrlRamFirmwareVersionByteLabel));
    public string CtrlRamFirmwareSubVersionByteLabel => Get(nameof(CtrlRamFirmwareSubVersionByteLabel));
    public string CtrlRamFirmwareVersionSourceDetail => Get(nameof(CtrlRamFirmwareVersionSourceDetail));
    public string CtrlRamFirmwareVersionEditUnavailableDetail => Get(nameof(CtrlRamFirmwareVersionEditUnavailableDetail));
    public string FormatCtrlRamFirmwareVersionInvalidByteDetail(string version, string subversion)
    {
        return Format("CtrlRamFirmwareVersionInvalidByteDetail", version, subversion);
    }
    public string AbCodeMergeTitle => Get(nameof(AbCodeMergeTitle));
    public string AbCodeMergeDetail => Get(nameof(AbCodeMergeDetail));
    public string AbSameTpOptionLabel => Get(nameof(AbSameTpOptionLabel));
    public string AbDummyDpOptionLabel => Get(nameof(AbDummyDpOptionLabel));
    public string AbDummyDpConfirmTitle => Get(nameof(AbDummyDpConfirmTitle));
    public string AbDummyDpConfirmDetail => Get(nameof(AbDummyDpConfirmDetail));
    public string AbDummyDpEnableLabel => Get(nameof(AbDummyDpEnableLabel));
    public string AbDummyDpDisabledDetail => Get(nameof(AbDummyDpDisabledDetail));
    public string AbSameTpLinkedLabel => Get(nameof(AbSameTpLinkedLabel));
    public string AbSameTpConflictTitle => Get(nameof(AbSameTpConflictTitle));
    public string AbSameTpConflictDetail => Get(nameof(AbSameTpConflictDetail));
    public string AbSameTpKeepALabel => Get(nameof(AbSameTpKeepALabel));
    public string AbSameTpKeepBLabel => Get(nameof(AbSameTpKeepBLabel));
    public string IcDetailTitle => Get(nameof(IcDetailTitle));
    public string IcDetailFamilyLabel => Get(nameof(IcDetailFamilyLabel));
    public string IcDetailReuseLabel => Get(nameof(IcDetailReuseLabel));
    public string IcDetailRuntimeLabel => Get(nameof(IcDetailRuntimeLabel));
    public string IcDetailEvidenceLabel => Get(nameof(IcDetailEvidenceLabel));
    public string IcDetailSupportLabel => Get(nameof(IcDetailSupportLabel));
    public string MergeModeTooltip => Get(nameof(MergeModeTooltip));
    public string WorkflowContextReplaceDetail => Get(nameof(WorkflowContextReplaceDetail));
    public string WorkflowContextMergeDetail => Get(nameof(WorkflowContextMergeDetail));
    public string WorkflowContextSafetyDetail => Get(nameof(WorkflowContextSafetyDetail));
    public string FirmwareNumberMismatchTitle => Get(nameof(FirmwareNumberMismatchTitle));
    public string FirmwareNumberMismatchDetail => Get(nameof(FirmwareNumberMismatchDetail));
    public string FirmwareNumberMismatchCurrentLabel => Get(nameof(FirmwareNumberMismatchCurrentLabel));
    public string FirmwareNumberMismatchDetectedLabel => Get(nameof(FirmwareNumberMismatchDetectedLabel));
    public string FirmwareNumberMismatchCancelLabel => Get("CancelLabel");
    public string FirmwareNumberMismatchSwitchLabel => Get(nameof(FirmwareNumberMismatchSwitchLabel));
    public string ContextUpdatedToastTitle => Get(nameof(ContextUpdatedToastTitle));
    public string FileDropRejectedTitle => Get(nameof(FileDropRejectedTitle));
    public string FileDropRejectedDetail => Get(nameof(FileDropRejectedDetail));
    public string FirmwareInspectionLoadingStatus => Get(nameof(FirmwareInspectionLoadingStatus));
    public string FirmwareInspectionLoadingTitle => Get(nameof(FirmwareInspectionLoadingTitle));
    public string FirmwareInspectionFailedTitle => Get(nameof(FirmwareInspectionFailedTitle));
    public string FirmwareInspectionCancelLabel => Get(nameof(FirmwareInspectionCancelLabel));
    public string FirmwareInspectionStaleFileStatus => Get(nameof(FirmwareInspectionStaleFileStatus));

    public string GetFirmwareInspectionProgressDetail(int completed, int total)
    {
        return Format("FirmwareInspectionProgressDetail", completed, total);
    }

    public string GetFirmwareInspectionFailureDetail(string failureType)
    {
        return Format("FirmwareInspectionFailureDetail", failureType);
    }

    public string UtilToolsLabel => Get(nameof(UtilToolsLabel));
    public string UtilToolsHomeTitle => Get(nameof(UtilToolsHomeTitle));
    public string UtilToolsHomeDetail => Get(nameof(UtilToolsHomeDetail));
    public string HexEditorContextInsertZeroBeforeLabel => Get(nameof(HexEditorContextInsertZeroBeforeLabel));
    public string HexEditorContextInsertZeroAfterLabel => Get(nameof(HexEditorContextInsertZeroAfterLabel));
    public string HexEditorContextInsertBytesBeforeLabel => Get(nameof(HexEditorContextInsertBytesBeforeLabel));
    public string HexEditorContextInsertBytesAfterLabel => Get(nameof(HexEditorContextInsertBytesAfterLabel));
    public string HexEditorContextDeleteByteLabel => Get(nameof(HexEditorContextDeleteByteLabel));
    public string HexEditorContextSetToZeroLabel => Get(nameof(HexEditorContextSetToZeroLabel));
    public string HexEditorContextSetToFfLabel => Get(nameof(HexEditorContextSetToFfLabel));
    public string HexEditorContextGoToBlockStartLabel => Get(nameof(HexEditorContextGoToBlockStartLabel));
    public string HexEditorContextGoToBlockEndLabel => Get(nameof(HexEditorContextGoToBlockEndLabel));
    public string HexEditorDiscardCancelLabel => Get(nameof(HexEditorDiscardCancelLabel));
    public string HexEditorDiscardConfirmLabel => Get(nameof(HexEditorDiscardConfirmLabel));
    public string HexEditorDiscardDetail => Get(nameof(HexEditorDiscardDetail));
    public string HexEditorDiscardTitle => Get(nameof(HexEditorDiscardTitle));
    public string HexEditorSourceReadyDetail => Get(nameof(HexEditorSourceReadyDetail));
    public string HexEditorSourceEmptyDetail => Get(nameof(HexEditorSourceEmptyDetail));
    public string HexEditorSaveCompletedDetail => Get(nameof(HexEditorSaveCompletedDetail));
    public string HexEditorFileOperationFailedDetail => Get(nameof(HexEditorFileOperationFailedDetail));
    public string HexEditorNothingToUndoDetail => Get(nameof(HexEditorNothingToUndoDetail));
    public string HexEditorNothingToRedoDetail => Get(nameof(HexEditorNothingToRedoDetail));
    public string HexEditorTitle => Get(nameof(HexEditorTitle));
    public string HexEditorDetail => Get(nameof(HexEditorDetail));
    public string HexEditorGoToAddressLabel => Get(nameof(HexEditorGoToAddressLabel));
    public string HexEditorAsciiSearchLabel => Get(nameof(HexEditorAsciiSearchLabel));
    public string HexEditorAsciiSearchPlaceholder => Get("HexEditorAsciiSearchLabel");
    public string HexEditorAsciiSearchNotFoundDetail => Get(nameof(HexEditorAsciiSearchNotFoundDetail));
    public string HexEditorInvalidAsciiSearchDetail => Get(nameof(HexEditorInvalidAsciiSearchDetail));
    public string HexEditorAsciiSearchFoundDetail => Get(nameof(HexEditorAsciiSearchFoundDetail));
    public string HexEditorAsciiSearchIndexTemplate => Get(nameof(HexEditorAsciiSearchIndexTemplate));
    public string HexEditorAsciiSearchWrappedLabel => Get(nameof(HexEditorAsciiSearchWrappedLabel));
    public string HexEditorChangeTitle => Get(nameof(HexEditorChangeTitle));
    public string HexEditorChangedBlocksLabel => Get(nameof(HexEditorChangedBlocksLabel));
    public string HexEditorNoChangedBlocksDetail => Get(nameof(HexEditorNoChangedBlocksDetail));
    public string HexEditorChangedBlockSelectedDetail => Get(nameof(HexEditorChangedBlockSelectedDetail));
    public string HexEditorSelectChangedBlockTooltip => Get(nameof(HexEditorSelectChangedBlockTooltip));
    public string HexEditorChangedBlockNavigationAccessibleTemplate => Get(nameof(HexEditorChangedBlockNavigationAccessibleTemplate));
    public string HexEditorChangedBlockValueReasonSingleTemplate => Get(nameof(HexEditorChangedBlockValueReasonSingleTemplate));
    public string HexEditorChangedBlockValueReasonMultipleTemplate => Get(nameof(HexEditorChangedBlockValueReasonMultipleTemplate));
    public string HexEditorChangedBlockInsertReasonTemplate => Get(nameof(HexEditorChangedBlockInsertReasonTemplate));
    public string HexEditorChangedBlockDeleteReasonTemplate => Get(nameof(HexEditorChangedBlockDeleteReasonTemplate));
    public string HexEditorChangedBlockReasonFallback => Get(nameof(HexEditorChangedBlockReasonFallback));
    public string HexEditorAddressColumnLabel => Get(nameof(HexEditorAddressColumnLabel));
    public string HexEditorAsciiColumnLabel => Get(nameof(HexEditorAsciiColumnLabel));
    public string HexEditorDocumentScrollBarAutomationName => Get(nameof(HexEditorDocumentScrollBarAutomationName));
    public string HexEditorShowOriginalRowsLabel => Get(nameof(HexEditorShowOriginalRowsLabel));
    public string HexEditorHexBytesLabel => Get(nameof(HexEditorHexBytesLabel));
    public string HexEditorWriteModeLabel => Get(nameof(HexEditorWriteModeLabel));
    public string HexEditorOverwriteModeLabel => Get(nameof(HexEditorOverwriteModeLabel));
    public string HexEditorFillModeLabel => Get(nameof(HexEditorFillModeLabel));
    public string HexEditorOverwriteModeTooltip => Get(nameof(HexEditorOverwriteModeTooltip));
    public string HexEditorFillModeTooltip => Get(nameof(HexEditorFillModeTooltip));
    public string HexEditorOverwriteGuidance => Get(nameof(HexEditorOverwriteGuidance));
    public string HexEditorFillGuidance => Get(nameof(HexEditorFillGuidance));
    public string HexEditorApplyChangeLabel => Get(nameof(HexEditorApplyChangeLabel));
    public string HexEditorHexBytesPlaceholder => Get(nameof(HexEditorHexBytesPlaceholder));
    public string HexEditorUndoLabel => Get(nameof(HexEditorUndoLabel));
    public string HexEditorRedoLabel => Get(nameof(HexEditorRedoLabel));
    public string HexEditorUndoTooltip => Get(nameof(HexEditorUndoTooltip));
    public string HexEditorRedoTooltip => Get(nameof(HexEditorRedoTooltip));
    public string HexEditorSaveAsTooltip => Get(nameof(HexEditorSaveAsTooltip));
    public string HexEditorEditByteLabel => Get(nameof(HexEditorEditByteLabel));
    public string HexEditorInvalidAddressDetail => Get(nameof(HexEditorInvalidAddressDetail));
    public string HexEditorInvalidByteDetail => Get(nameof(HexEditorInvalidByteDetail));
    public string HexEditorInvalidRangeDetail => Get(nameof(HexEditorInvalidRangeDetail));
    public string HexEditorInputExceedsRangeDetail => Get(nameof(HexEditorInputExceedsRangeDetail));
    public string HexEditorInvalidByteCountDetail => Get(nameof(HexEditorInvalidByteCountDetail));
    public string HexEditorInsertBytesBeforeTitle => Get(nameof(HexEditorInsertBytesBeforeTitle));
    public string HexEditorInsertBytesAfterTitle => Get(nameof(HexEditorInsertBytesAfterTitle));
    public string HexEditorInsertBytesDetail => Get(nameof(HexEditorInsertBytesDetail));
    public string HexEditorInsertByteCountLabel => Get(nameof(HexEditorInsertByteCountLabel));
    public string HexEditorInsertBytesMaximumTemplate => Get(nameof(HexEditorInsertBytesMaximumTemplate));
    public string HexEditorInsertBytesActionLabel => Get(nameof(HexEditorInsertBytesActionLabel));
}

#pragma warning restore CS1591
