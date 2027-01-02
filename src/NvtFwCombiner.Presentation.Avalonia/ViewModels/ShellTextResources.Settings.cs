// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    internal string? FormatVersionStatusTip(string status, string version)
    {
        return Find(status + "Tip") is { } tip ? string.Format(System.Globalization.CultureInfo.CurrentCulture, tip, version) : null;
    }

    internal string FormatEventBufferFormatIssues(IReadOnlyList<EventBufferFormatConfigurationIssue> issues)
    {
        return issues.Count == 0 ? EventBufferFormatInvalidLabel : string.Join("\n\n", issues.Select(issue =>
        {
            string key = issue.Code switch
            {
                EventBufferFormatConfigurationIssueCode.MissingEntries or EventBufferFormatConfigurationIssueCode.MissingEntry =>
                    "EventBufferFormatEntryRequiredLabel",
                EventBufferFormatConfigurationIssueCode.UnknownIdentity => "EventBufferFormatIdentityRequiredLabel",
                EventBufferFormatConfigurationIssueCode.ValueOutOfRange => "EventBufferFormatValueOutOfRangeLabel",
                EventBufferFormatConfigurationIssueCode.MissingValues => "EventBufferFormatValuesRequiredLabel",
                EventBufferFormatConfigurationIssueCode.DuplicateValue => "EventBufferFormatDuplicateValueLabel",
                EventBufferFormatConfigurationIssueCode.ConflictingValue => "EventBufferFormatConflictingValueLabel",
                EventBufferFormatConfigurationIssueCode.DuplicateIdentity => "EventBufferFormatDuplicateIdentityLabel",
                _ => throw new ArgumentOutOfRangeException(nameof(issues)),
            };
            object entry = issue.Code == EventBufferFormatConfigurationIssueCode.MissingEntries
                ? Get("EventBufferFormatAllEntries") : issue.EntryIndex + 1;
            return Format(key, entry, issue.RecognitionValue);
        }));
    }

    internal string FormatToolchainIssues(IEnumerable<(ToolchainRuntimeConfigurationIssue Issue, string? Path)> issues)
    {
        return string.Join("\n\n", issues.Select(item => FormatToolchainFailure(item.Issue.Code switch
        {
            "toolchain-runtime.configuration.save-failed" => "ToolchainSaveFailed",
            "toolchain-runtime.configuration.read-failed" => "ToolchainReadFailed",
            "toolchain-runtime.configuration.invalid" => "ToolchainConfigurationInvalid",
            "toolchain-runtime.candidate.identity-changed" => "ToolchainIdentityChanged",
            ExternalProcessorEnvironmentIssueCodes.RuntimeBundledMissing => "ToolchainBundledMissing",
            ExternalProcessorEnvironmentIssueCodes.RuntimeToolMissing => "ToolchainToolMissing",
            ExternalProcessorEnvironmentIssueCodes.RuntimeTrustStagingFailed => "ToolchainVerificationStartFailed",
            ExternalProcessorEnvironmentIssueCodes.RuntimeTrustProbeFailed or ExternalProcessorEnvironmentIssueCodes.RuntimeTrustTimeout => "ToolchainVerificationIncomplete",
            ExternalProcessorEnvironmentIssueCodes.RuntimeTrustRevocationUnavailable => "ToolchainRevocationUnavailable",
            ExternalProcessorEnvironmentIssueCodes.RuntimeCandidateInspectFailed or "toolchain-runtime.candidate.inspect-failed" => "ToolchainInspectFailed",
            ExternalProcessorEnvironmentIssueCodes.RuntimeImageMalformed => "ToolchainImageInvalid",
            _ => "ToolchainInvalidHint",
        }, item.Path)).Distinct(StringComparer.Ordinal));
    }

    public string SettingsAppGroupLabel => Get(nameof(SettingsAppGroupLabel));
    public string SettingsBuildGroupLabel => Get(nameof(SettingsBuildGroupLabel));
    public string SettingsAboutGroupLabel => Get(nameof(SettingsAboutGroupLabel));
    public string SettingsOverviewNavigationLabel => Get(nameof(SettingsOverviewNavigationLabel));
    public string SettingsPreferencesNavigationLabel => Get(nameof(SettingsPreferencesNavigationLabel));
    public string EventBufferFormatNavigationLabel => Get(nameof(EventBufferFormatNavigationLabel));
    public string EventBufferFormatTitle => Get(nameof(EventBufferFormatTitle));
    public string EventBufferVersionLabel => Get(nameof(EventBufferVersionLabel));
    public string FirmwareFooterDateLabel => Get(nameof(FirmwareFooterDateLabel));
    public string FirmwareFooterMethodLabel => Get(nameof(FirmwareFooterMethodLabel));
    public string FirmwareFooterTimeLabel => Get(nameof(FirmwareFooterTimeLabel));
    public string FirmwareFooterValueLabel => Get(nameof(FirmwareFooterValueLabel));

    /// <summary>Label for the profile-selected version in an LDC input.</summary>
    public string LdcVersionLabel => Get(nameof(LdcVersionLabel));
    public string EventBufferFormatSubtitle => Get(nameof(EventBufferFormatSubtitle));
    public string EventBufferFormatUniqueIdLabel => Get(nameof(EventBufferFormatUniqueIdLabel));
    public string EventBufferFormatAliasLabel => Get(nameof(EventBufferFormatAliasLabel));
    public string EventBufferFormatAliasPlaceholder => Get(nameof(EventBufferFormatAliasPlaceholder));
    public string EventBufferFormatRecognitionValuesLabel => Get(nameof(EventBufferFormatRecognitionValuesLabel));
    public string EventBufferFormatAddLabel => Get(nameof(EventBufferFormatAddLabel));
    public string EventBufferFormatAddValueLabel => Get(nameof(EventBufferFormatAddValueLabel));
    public string EventBufferFormatRemoveValueLabel => Get(nameof(EventBufferFormatRemoveValueLabel));
    public string EventBufferFormatRecognitionValueLabel => Get(nameof(EventBufferFormatRecognitionValueLabel));
    public string EventBufferFormatIdentityHint => Get(nameof(EventBufferFormatIdentityHint));
    public string EventBufferFormatRecognitionValuesHint => Get(nameof(EventBufferFormatRecognitionValuesHint));
    public string EventBufferFormatRestoreDefaultsLabel => Get(nameof(EventBufferFormatRestoreDefaultsLabel));
    public string EventBufferFormatDiscardChangesLabel => Get(nameof(EventBufferFormatDiscardChangesLabel));
    public string EventBufferFormatSaveApplyLabel => Get(nameof(EventBufferFormatSaveApplyLabel));
    public string EventBufferFormatReloadLabel => Get(nameof(EventBufferFormatReloadLabel));
    public string EventBufferFormatReloadHint => Get(nameof(EventBufferFormatReloadHint));
    public string EventBufferFormatNoUnsavedChangesLabel => Get(nameof(EventBufferFormatNoUnsavedChangesLabel));
    public string EventBufferFormatUnsavedChangesLabel => Get(nameof(EventBufferFormatUnsavedChangesLabel));
    public string EventBufferFormatSavingLabel => Get(nameof(EventBufferFormatSavingLabel));
    public string EventBufferFormatOutputStartLabel => Get(nameof(EventBufferFormatOutputStartLabel));
    public string EventBufferFormatLoadingLabel => Get(nameof(EventBufferFormatLoadingLabel));
    public string EventBufferFormatMissingLabel => Get(nameof(EventBufferFormatMissingLabel));
    public string EventBufferFormatInvalidLabel => Get(nameof(EventBufferFormatInvalidLabel));
    public string EventBufferFormatLoadFailedLabel => Get(nameof(EventBufferFormatLoadFailedLabel));
    public string EventBufferFormatSaveFailedLabel => Get(nameof(EventBufferFormatSaveFailedLabel));
    public string EventBufferFormatReadFailedLabel => Get(nameof(EventBufferFormatReadFailedLabel));
    public string EventBufferFormatScopeMismatchLabel => Get(nameof(EventBufferFormatScopeMismatchLabel));
    public string EventBufferFormatInvalidDocumentLabel => Get(nameof(EventBufferFormatInvalidDocumentLabel));
    public string EventBufferFormatSavedLabel => Get(nameof(EventBufferFormatSavedLabel));
    public string EventBufferFormatBuiltInHint => Get(nameof(EventBufferFormatBuiltInHint));
    public string EventBufferFormatBuiltInLabel => Get(nameof(EventBufferFormatBuiltInLabel));
    public string EventBufferFormatReapplyFailedLabel => Get(nameof(EventBufferFormatReapplyFailedLabel));
    public string EventBufferFormatDiscardConfirmationTitle => Get(nameof(EventBufferFormatDiscardConfirmationTitle));
    public string EventBufferFormatDiscardConfirmationDetail => Get(nameof(EventBufferFormatDiscardConfirmationDetail));
    public string EventBufferFormatKeepEditingLabel => Get(nameof(EventBufferFormatKeepEditingLabel));
    public string SettingsOverviewSubtitle => Get(nameof(SettingsOverviewSubtitle));
    public string SettingsCapabilitiesTitle => Get(nameof(SettingsCapabilitiesTitle));
    public string SettingsCapabilitiesSubtitle => Get(nameof(SettingsCapabilitiesSubtitle));
    public string SettingsPreferencesSubtitle => Get(nameof(SettingsPreferencesSubtitle));
    public string ThemeLabel => Get(nameof(ThemeLabel));
    public string LanguageLabel => Get(nameof(LanguageLabel));
    public string SystemThemeChoiceLabel => Get(nameof(SystemThemeChoiceLabel));
    public string LightThemeChoiceLabel => Get(nameof(LightThemeChoiceLabel));
    public string DarkThemeChoiceLabel => Get(nameof(DarkThemeChoiceLabel));
    public string EnglishLanguageChoiceLabel => Get(nameof(EnglishLanguageChoiceLabel));
    public string ChineseTraditionalLanguageChoiceLabel => Get(nameof(ChineseTraditionalLanguageChoiceLabel));
    public string ReducedMotionLabel => Get(nameof(ReducedMotionLabel));
    public string ReducedMotionDescription => Get(nameof(ReducedMotionDescription));
    public string ExpandInputDetailsLabel => Get(nameof(ExpandInputDetailsLabel));
    public string ExpandInputDetailsDescription => Get(nameof(ExpandInputDetailsDescription));
    public string SupportMatrixTitle => Get(nameof(SupportMatrixTitle));
    public string SupportMatrixSubtitle => Get(nameof(SupportMatrixSubtitle));
    public string SupportMatrixIcLabel => Get("IcLabel");
    public string SupportMatrixIcCountLabel => Get(nameof(SupportMatrixIcCountLabel));
    public string SupportMatrixMapVariantLabel => Get(nameof(SupportMatrixMapVariantLabel));
    public string SupportMatrixAuthoringLabel => Get(nameof(SupportMatrixAuthoringLabel));
    public string SupportMatrixExecutionLabel => Get(nameof(SupportMatrixExecutionLabel));
    public string SupportMatrixPublicationLabel => Get(nameof(SupportMatrixPublicationLabel));
    public string SupportMatrixEvidenceLabel => Get(nameof(SupportMatrixEvidenceLabel));
    public string SupportMatrixBlockerLabel => Get(nameof(SupportMatrixBlockerLabel));
    public string SupportMatrixCatalogLabel => Get("CatalogLabel");
    public string SupportMatrixCatalogDetailsLabel => Get(nameof(SupportMatrixCatalogDetailsLabel));
    public string SupportMatrixSourceHashLabel => Get(nameof(SupportMatrixSourceHashLabel));
    public string SupportMatrixResolutionTokenLabel => Get(nameof(SupportMatrixResolutionTokenLabel));
    public string SupportMatrixFingerprintLabel => Get(nameof(SupportMatrixFingerprintLabel));
    public string SupportMatrixNoBlockerLabel => Get(nameof(SupportMatrixNoBlockerLabel));
    public string SupportMatrixLegendTitle => Get(nameof(SupportMatrixLegendTitle));
    public string SupportMatrixReviewedEvidenceLabel => Get("VerifiedLabel");
    public string SupportMatrixContractOnlyLabel => Get("UnverifiedLabel");
    public string SupportMatrixReviewRequiredLabel => Get(nameof(SupportMatrixReviewRequiredLabel));
    public string SupportMatrixBlockedLabel => Get("BlockedLabel");
    public string SupportMatrixNotDeclaredLabel => Get(nameof(SupportMatrixNotDeclaredLabel));
    public string SupportMatrixHoverHint => Get(nameof(SupportMatrixHoverHint));
    public string SupportMatrixLoadingTitle => Get(nameof(SupportMatrixLoadingTitle));
    public string SupportMatrixLoadingDetail => Get(nameof(SupportMatrixLoadingDetail));
    public string SupportMatrixEmptyTitle => Get(nameof(SupportMatrixEmptyTitle));
    public string SupportMatrixEmptyDetail => Get(nameof(SupportMatrixEmptyDetail));
    public string SupportMatrixColdStartTitle => Get(nameof(SupportMatrixColdStartTitle));
    public string SupportMatrixColdStartDetail => Get(nameof(SupportMatrixColdStartDetail));
    public string SupportMatrixLastKnownGoodTitle => Get(nameof(SupportMatrixLastKnownGoodTitle));
    public string SupportMatrixLastKnownGoodDetail => Get(nameof(SupportMatrixLastKnownGoodDetail));
    public string NotAvailableLabel => Get(nameof(NotAvailableLabel));

    public string FormatSupportMatrixRouteCount(int count)
    {
        return Format(count == 1 ? "SupportMatrixRouteCountSingle" : "SupportMatrixRouteCount", count);
    }

    public string SupportMatrixCatalogStateValue(
        CanonicalSupportMatrixCatalogState state)
    {
        return state switch
        {
            CanonicalSupportMatrixCatalogState.Loading => Get("LoadingLabel"),
            CanonicalSupportMatrixCatalogState.Current => Get("CurrentLabel"),
            CanonicalSupportMatrixCatalogState.LastKnownGood => Get("SupportMatrixLastKnownGood"),
            CanonicalSupportMatrixCatalogState.ColdStartBlocked => Get("SupportMatrixColdStartBlocked"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
    }

    public string SupportMatrixAuthoringValue(
        CapabilityAuthoringAvailability value)
    {
        return value switch
        {
            CapabilityAuthoringAvailability.Available => Get("AvailableLabel"),
            CapabilityAuthoringAvailability.Unavailable => Get("SupportUnavailable"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixPublicationValue(CapabilityPublicationStatus value)
    {
        return value switch
        {
            CapabilityPublicationStatus.Supported => Get("CapabilityPublicationStatusSupported"),
            CapabilityPublicationStatus.Candidate => Get("CapabilityPublicationStatusCandidate"),
            CapabilityPublicationStatus.Internal => Get("CapabilityPublicationStatusInternal"),
            CapabilityPublicationStatus.TestOnly => Get("CapabilityPublicationStatusTestOnly"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixExecutionValue(CanonicalSupportMatrixExecutionState value)
    {
        return value switch
        {
            CanonicalSupportMatrixExecutionState.Admitted => Get("SupportExecutionAdmitted"),
            CanonicalSupportMatrixExecutionState.RequiresAuthoringCompilation => Get("SupportExecutionRequiresAuthoringCompilation"),
            CanonicalSupportMatrixExecutionState.Unavailable => Get("SupportUnavailable"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixEvidenceValue(CapabilityEvidenceStatus value)
    {
        return value switch
        {
            CapabilityEvidenceStatus.DirectGolden => Get("CapabilityEvidenceStatusDirectGolden"),
            CapabilityEvidenceStatus.ApprovedAlias => Get("CapabilityEvidenceStatusApprovedAlias"),
            CapabilityEvidenceStatus.SyntheticOracle => Get("CapabilityEvidenceStatusSyntheticOracle"),
            CapabilityEvidenceStatus.ContractOnly => Get("CapabilityEvidenceStatusContractOnly"),
            CapabilityEvidenceStatus.Missing => Get("CapabilityEvidenceStatusMissing"),
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    public string SupportMatrixBlockerValue(
        CanonicalSupportMatrixBlockerKind value)
    {
        return value switch
        {
            CanonicalSupportMatrixBlockerKind.AuthoringUnavailable => Get("SupportBlockerAuthoringUnavailable"),
            CanonicalSupportMatrixBlockerKind.ExecutionUnavailable => Get("SupportBlockerExecutionUnavailable"),
            CanonicalSupportMatrixBlockerKind.CertificationInconsistency => Get("SupportBlockerCertificationInconsistency"),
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
        ShellTextResources text = For(language);
        return workflowId switch
        {
            ExperienceIds.StandardMerge => text.Get("SupportMatrixStandardMerge"),
            ExperienceIds.AbMerge => text.Get("SupportMatrixAbMerge"),
            ExperienceIds.GeneralMerge => text.Get("SupportMatrixGeneralMerge"),
            ExperienceIds.DpReplace => text.Get("SupportMatrixDpReplace"),
            ExperienceIds.CtrlRamReplace => text.Get("SupportMatrixCtrlRamReplace"),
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
