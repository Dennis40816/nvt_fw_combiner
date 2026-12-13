// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string SettingsAppGroupLabel => SelectLanguage("App", "程式");
    public string SettingsBuildGroupLabel => SelectLanguage("Build", "建置");
    public string SettingsAboutGroupLabel => SelectLanguage("About", "關於");

    public string SettingsOverviewNavigationLabel { get; private init; } = string.Empty;

    public string SettingsPreferencesNavigationLabel { get; private init; } = string.Empty;

    public string EventBufferFormatNavigationLabel { get; private init; } = string.Empty;

    public string EventBufferFormatTitle { get; private init; } = string.Empty;
    public string EventBufferVersionLabel { get; private init; } = string.Empty;

    /// <summary>Label for the profile-selected version in an LDC input.</summary>
    public string LdcVersionLabel { get; private init; } = string.Empty;

    public string EventBufferFormatSubtitle { get; private init; } = string.Empty;

    public string EventBufferFormatUniqueIdLabel { get; private init; } = string.Empty;

    public string EventBufferFormatAliasLabel { get; private init; } = string.Empty;

    public string EventBufferFormatRecognitionValuesLabel { get; private init; } = string.Empty;

    public string EventBufferFormatOutputEffectLabel { get; private init; } = string.Empty;

    public string EventBufferFormatAddValueLabel { get; private init; } = string.Empty;

    public string EventBufferFormatRemoveValueLabel { get; private init; } = string.Empty;

    public string EventBufferFormatRecognitionValueLabel { get; private init; } = string.Empty;

    public string EventBufferFormatIdentityHint { get; private init; } = string.Empty;

    public string EventBufferFormatAliasHint { get; private init; } = string.Empty;

    public string EventBufferFormatRecognitionValuesHint { get; private init; } = string.Empty;

    public string EventBufferFormatRestoreDefaultsLabel { get; private init; } = string.Empty;

    public string EventBufferFormatDiscardChangesLabel { get; private init; } = string.Empty;

    public string EventBufferFormatSaveApplyLabel { get; private init; } = string.Empty;

    public string EventBufferFormatReloadLabel { get; private init; } = string.Empty;

    public string EventBufferFormatReloadHint { get; private init; } = string.Empty;

    public string EventBufferFormatNoUnsavedChangesLabel { get; private init; } = string.Empty;

    public string EventBufferFormatUnsavedChangesLabel { get; private init; } = string.Empty;

    public string EventBufferFormatSavingLabel { get; private init; } = string.Empty;

    public string EventBufferFormatInvalidHexLabel { get; private init; } = string.Empty;

    public string EventBufferFormatValuesRequiredLabel { get; private init; } = string.Empty;

    public string EventBufferFormatIdentityRequiredLabel { get; private init; } = string.Empty;

    public string EventBufferFormatEntryRequiredLabel { get; private init; } = string.Empty;

    public string EventBufferFormatEntryLabel { get; private init; } = string.Empty;

    public string EventBufferFormatDuplicateIdentityLabel { get; private init; } = string.Empty;

    public string EventBufferFormatValueOutOfRangeLabel { get; private init; } = string.Empty;

    public string EventBufferFormatDuplicateValueLabel { get; private init; } = string.Empty;

    public string EventBufferFormatConflictingValueLabel { get; private init; } = string.Empty;

    public string EventBufferFormatOutputStartLabel { get; private init; } = string.Empty;

    public string EventBufferFormatOutputAppliesToLabel { get; private init; } = string.Empty;

    public string EventBufferFormatLoadingLabel { get; private init; } = string.Empty;

    public string EventBufferFormatMissingLabel { get; private init; } = string.Empty;

    public string EventBufferFormatInvalidLabel { get; private init; } = string.Empty;

    public string EventBufferFormatLoadFailedLabel { get; private init; } = string.Empty;

    public string EventBufferFormatSaveFailedLabel { get; private init; } = string.Empty;
    public string EventBufferFormatReadFailedLabel { get; private init; } = string.Empty;
    public string EventBufferFormatScopeMismatchLabel { get; private init; } = string.Empty;
    public string EventBufferFormatInvalidDocumentLabel { get; private init; } = string.Empty;

    public string EventBufferFormatSavedLabel { get; private init; } = string.Empty;
    public string EventBufferFormatBuiltInLabel { get; private init; } = string.Empty;
    public string EventBufferFormatReapplyFailedLabel { get; private init; } = string.Empty;

    public string EventBufferFormatDiscardConfirmationTitle { get; private init; } = string.Empty;

    public string EventBufferFormatDiscardConfirmationDetail { get; private init; } = string.Empty;

    public string EventBufferFormatKeepEditingLabel { get; private init; } = string.Empty;

    public string SettingsOverviewTitle { get; private init; } = string.Empty;

    public string SettingsOverviewSubtitle { get; private init; } = string.Empty;

    public string SettingsCapabilitiesTitle { get; private init; } = string.Empty;

    public string SettingsCapabilitiesSubtitle { get; private init; } = string.Empty;

    public string SettingsPreferencesTitle { get; private init; } = string.Empty;

    public string SettingsPreferencesSubtitle { get; private init; } = string.Empty;

    public string ThemeLabel { get; private init; } = string.Empty;

    public string LanguageLabel { get; private init; } = string.Empty;

    public string SystemThemeChoiceLabel { get; private init; } = string.Empty;

    public string LightThemeChoiceLabel { get; private init; } = string.Empty;

    public string DarkThemeChoiceLabel { get; private init; } = string.Empty;

    public string EnglishLanguageChoiceLabel { get; private init; } = string.Empty;

    public string ChineseTraditionalLanguageChoiceLabel { get; private init; } = string.Empty;

    public string ReducedMotionLabel { get; private init; } = string.Empty;

    public string ReducedMotionDescription { get; private init; } = string.Empty;

    public string ExpandInputDetailsLabel { get; private init; } = string.Empty;

    public string ExpandInputDetailsDescription { get; private init; } = string.Empty;

    public string SupportMatrixTitle { get; private init; } = string.Empty;

    public string SupportMatrixSubtitle { get; private init; } = string.Empty;

    public string SupportMatrixIcLabel { get; private init; } = string.Empty;

    public string SupportMatrixIcCountLabel { get; private init; } = string.Empty;

    public string SupportMatrixMapVariantLabel { get; private init; } = string.Empty;

    public string SupportMatrixAuthoringLabel { get; private init; } = string.Empty;

    public string SupportMatrixExecutionLabel { get; private init; } = string.Empty;

    public string SupportMatrixPublicationLabel { get; private init; } = string.Empty;

    public string SupportMatrixEvidenceLabel { get; private init; } = string.Empty;

    public string SupportMatrixBlockerLabel { get; private init; } = string.Empty;

    public string SupportMatrixCatalogLabel { get; private init; } = string.Empty;

    public string SupportMatrixCatalogDetailsLabel { get; private init; } = string.Empty;

    public string SupportMatrixSourceHashLabel { get; private init; } = string.Empty;

    public string SupportMatrixResolutionTokenLabel { get; private init; } = string.Empty;

    public string SupportMatrixFingerprintLabel { get; private init; } = string.Empty;

    public string SupportMatrixNoBlockerLabel { get; private init; } = string.Empty;

    public string SupportMatrixLegendTitle { get; private init; } = string.Empty;

    public string SupportMatrixReviewedEvidenceLabel { get; private init; } = string.Empty;

    public string SupportMatrixContractOnlyLabel { get; private init; } = string.Empty;

    public string SupportMatrixReviewRequiredLabel { get; private init; } = string.Empty;

    public string SupportMatrixBlockedLabel { get; private init; } = string.Empty;

    public string SupportMatrixNotDeclaredLabel { get; private init; } = string.Empty;

    public string SupportMatrixHoverHint { get; private init; } = string.Empty;

    public string SupportMatrixLoadingTitle { get; private init; } = string.Empty;

    public string SupportMatrixLoadingDetail { get; private init; } = string.Empty;

    public string SupportMatrixEmptyTitle { get; private init; } = string.Empty;

    public string SupportMatrixEmptyDetail { get; private init; } = string.Empty;

    public string SupportMatrixColdStartTitle { get; private init; } = string.Empty;

    public string SupportMatrixColdStartDetail { get; private init; } = string.Empty;

    public string SupportMatrixLastKnownGoodTitle { get; private init; } = string.Empty;

    public string SupportMatrixLastKnownGoodDetail { get; private init; } = string.Empty;

    public string NotAvailableLabel { get; private init; } = string.Empty;

    public string FormatSupportMatrixRouteCount(int count)
    {
        return SelectLanguage($"{count} {(count == 1 ? "route" : "routes")}", $"{count} 條路徑");
    }

    public string SupportMatrixCatalogStateValue(
        CanonicalSupportMatrixCatalogState state)
    {
        return state switch
        {
            CanonicalSupportMatrixCatalogState.Loading => SelectLanguage("Loading", "載入中"),
            CanonicalSupportMatrixCatalogState.Current => SelectLanguage("Current", "目前版本"),
            CanonicalSupportMatrixCatalogState.LastKnownGood => SelectLanguage("Last known good", "最後可用版本"),
            CanonicalSupportMatrixCatalogState.ColdStartBlocked => SelectLanguage("Cold start blocked", "啟動受阻"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
    }

    public string SupportMatrixAuthoringValue(
        CapabilityAuthoringAvailability value)
    {
        return value switch
        {
            CapabilityAuthoringAvailability.Available => SelectLanguage("Available", "可用"),
            CapabilityAuthoringAvailability.Unavailable => SelectLanguage("Unavailable", "不可用"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixPublicationValue(CapabilityPublicationStatus value)
    {
        return value switch
        {
            CapabilityPublicationStatus.Supported => SelectLanguage("Supported", "已支援"),
            CapabilityPublicationStatus.Candidate => SelectLanguage("Candidate", "候選"),
            CapabilityPublicationStatus.Internal => SelectLanguage("Internal", "內部"),
            CapabilityPublicationStatus.TestOnly => SelectLanguage("Test only", "僅測試"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixExecutionValue(CanonicalSupportMatrixExecutionState value)
    {
        return value switch
        {
            CanonicalSupportMatrixExecutionState.Admitted => SelectLanguage("Admitted", "已准入"),
            CanonicalSupportMatrixExecutionState.RequiresAuthoringCompilation => SelectLanguage("Requires authoring compilation", "需先完成編輯設定編譯"),
            CanonicalSupportMatrixExecutionState.Unavailable => SelectLanguage("Unavailable", "不可用"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixEvidenceValue(CapabilityEvidenceStatus value)
    {
        return value switch
        {
            CapabilityEvidenceStatus.DirectGolden => SelectLanguage("Direct golden", "Golden 直接驗證"),
            CapabilityEvidenceStatus.ApprovedAlias => SelectLanguage("Approved alias", "已核准別名"),
            CapabilityEvidenceStatus.SyntheticOracle => SelectLanguage("Synthetic oracle", "合成判定基準"),
            CapabilityEvidenceStatus.ContractOnly => SelectLanguage("Unverified (contract only)", "未驗證（僅有定義）"),
            CapabilityEvidenceStatus.Missing => SelectLanguage("Unverified (missing evidence)", "未驗證（缺少證據）"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixBlockerValue(
        CanonicalSupportMatrixBlockerKind value)
    {
        return value switch
        {
            CanonicalSupportMatrixBlockerKind.AuthoringUnavailable => SelectLanguage("Authoring unavailable", "編輯不可用"),
            CanonicalSupportMatrixBlockerKind.ExecutionUnavailable => SelectLanguage("Execution unavailable", "執行不可用"),
            CanonicalSupportMatrixBlockerKind.CertificationInconsistency => SelectLanguage("Certification inconsistency", "認證資訊不一致"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixCellStatusValue(SupportMatrixCellStatus value)
    {
        return value switch
        {
            SupportMatrixCellStatus.ReviewedEvidence => SupportMatrixReviewedEvidenceLabel,
            SupportMatrixCellStatus.ContractOnly => SupportMatrixContractOnlyLabel,
            SupportMatrixCellStatus.ReviewRequired => SupportMatrixReviewRequiredLabel,
            SupportMatrixCellStatus.Blocked => SupportMatrixBlockedLabel,
            SupportMatrixCellStatus.NotDeclared => SupportMatrixNotDeclaredLabel,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public static string SupportMatrixWorkflowValue(string workflowId, ShellLanguage language = ShellLanguage.English)
    {
        return workflowId switch
        {
            ExperienceIds.StandardMerge => "Standard Merge",
            ExperienceIds.AbMerge => "AB Merge",
            ExperienceIds.GeneralMerge => language == ShellLanguage.ChineseTraditional ? "自訂合併" : "Customized Merge",
            ExperienceIds.DpReplace => "DP Replace",
            ExperienceIds.CtrlRamReplace => "CtrlRAM Replace",
            ExperienceIds.GeneralReplace => language == ShellLanguage.ChineseTraditional ? "自訂取代" : "Customized Replace",
            _ => workflowId,
        };
    }

    public static string SupportMatrixIcCountValue(string icCountVariant)
    {
        return icCountVariant switch
        {
            "selector-free" or "not-applicable" => "—",
            "1-ic" => "1 IC",
            "2-ic" => "2 IC",
            "3-ic" => "3 IC",
            "2-8-ic" => "2–8 IC",
            "2-plus-ic" => "2+ IC",
            _ => icCountVariant,
        };
    }
}

#pragma warning restore CS1591
