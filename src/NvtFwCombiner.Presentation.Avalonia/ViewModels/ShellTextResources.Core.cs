// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public ShellLanguage Language { get; }

    public string ProductTitle => Get(nameof(ProductTitle));
    public string HomeLabel => Get(nameof(HomeLabel));
    public string CatalogLoadingTitle => Get(nameof(CatalogLoadingTitle));
    public string CatalogLoadingDetail => Get(nameof(CatalogLoadingDetail));
    public string CatalogMaterializingDetail => Get(nameof(CatalogMaterializingDetail));
    public string CatalogApplyingDetail => Get(nameof(CatalogApplyingDetail));
    public string CatalogLoadingFailedTitle => Get(nameof(CatalogLoadingFailedTitle));
    public string CatalogLoadingFailedDetail => Get(nameof(CatalogLoadingFailedDetail));
    public string RetryLabel => Get(nameof(RetryLabel));
    public string CancelStartupLabel => Get(nameof(CancelStartupLabel));
    public string PreloadStatusTitle => Get(nameof(PreloadStatusTitle));
    public string PreloadHistoryTitle => Get(nameof(PreloadHistoryTitle));
    public string PreloadReportTitle => Get(nameof(PreloadReportTitle));
    public string PreloadExternalEnvironmentTitle => Get("ExternalToolsLabel");
    public string PreloadViewsTitle => Get(nameof(PreloadViewsTitle));
    public string PreloadPendingDetail => Get(nameof(PreloadPendingDetail));
    public string PreloadBlockedDetail => Get(nameof(PreloadBlockedDetail));
    public string PreloadRunningDetail => Get(nameof(PreloadRunningDetail));
    public string PreloadSucceededDetail => Get(nameof(PreloadSucceededDetail));
    public string PreloadFailedDetail => Get("NeedsAttentionLabel");
    public string PreloadSkippedDetail => Get(nameof(PreloadSkippedDetail));
    public string PreloadCancelledDetail => Get(nameof(PreloadCancelledDetail));
    public string SkipPreloadLabel => Get(nameof(SkipPreloadLabel));
    public string CancelPreloadLabel => Get(nameof(CancelPreloadLabel));
    public string LocalStateSaveFailedTitle => Get(nameof(LocalStateSaveFailedTitle));
    public string LocalStateSaveFailedDetailFormat => Get(nameof(LocalStateSaveFailedDetailFormat));
    public string LocalStateSaveAccessDeniedReason => Get(nameof(LocalStateSaveAccessDeniedReason));
    public string LocalStateSaveStorageFullReason => Get(nameof(LocalStateSaveStorageFullReason));
    public string LocalStateSaveFileInUseReason => Get(nameof(LocalStateSaveFileInUseReason));
    public string LocalStateSaveTooLargeReason => Get(nameof(LocalStateSaveTooLargeReason));
    public string LocalStateSaveUnexpectedReason => Get(nameof(LocalStateSaveUnexpectedReason));
    public string LocalStateSaveRedirectedReason => Get(nameof(LocalStateSaveRedirectedReason));
    public string LocalStateSaveRedirectedHelp => Get(nameof(LocalStateSaveRedirectedHelp));
    public string LocalStateSaveDiagnosticFormat => Get(nameof(LocalStateSaveDiagnosticFormat));
    public string LocalStateSaveRetryUnavailableReason => Get(nameof(LocalStateSaveRetryUnavailableReason));
    public string LocalStateReportHistoryLabel => Get("RunReportsLabel");
    public string LocalStatePreferencesLabel => Get("SettingsPreferencesTitle");
    public string BuildActionLabel => Get(nameof(BuildActionLabel));
    public string PreviewRunProgressAccessibleLabel => Get(nameof(PreviewRunProgressAccessibleLabel));
    public string BuildRunProgressAccessibleLabel => Get(nameof(BuildRunProgressAccessibleLabel));
    public string DeviceContextTitle => Get(nameof(DeviceContextTitle));
    public string IcLabel => Get(nameof(IcLabel));
    public string NumberLabel => Get(nameof(NumberLabel));
    public string DeviceContextStatus => Get(nameof(DeviceContextStatus));

    public PlanningCardText SettingsPreview { get; }

    public PlanningCardText MergePreview { get; }

    public PlanningCardText ReplacePreview { get; }

    public string InitialRunTitle => Get(nameof(InitialRunTitle));
    public string InitialRunDetail => Get(nameof(InitialRunDetail));
    public string NoOutputLabel => Get(nameof(NoOutputLabel));
    public string WaitingForRequiredInputsLabel => Get(nameof(WaitingForRequiredInputsLabel));
    public string WorkflowKicker => Get(nameof(WorkflowKicker));
    public string NavigationClearTitle => Get(nameof(NavigationClearTitle));
    public string NavigationClearDetail => Get(nameof(NavigationClearDetail));
    public string NavigationClearConfirmLabel => Get(nameof(NavigationClearConfirmLabel));
    public string NavigationClearCancelLabel => Get(nameof(NavigationClearCancelLabel));
    public string OpenLabel => Get(nameof(OpenLabel));
    public string LoadJsonLabel => Get(nameof(LoadJsonLabel));
    public string LoadJsonTooltip => Get(nameof(LoadJsonTooltip));
    public string BackTooltip => Get(nameof(BackTooltip));
    public string ModeLabel => Get(nameof(ModeLabel));
    public string TargetsLabel => Get(nameof(TargetsLabel));
    public string OutputDeliveryTitle => Get(nameof(OutputDeliveryTitle));
    public string OutputDeliverySummary => Get(nameof(OutputDeliverySummary));
    public string OutputDeliveryBundleLabel => Get(nameof(OutputDeliveryBundleLabel));
    public string OutputDeliverySectionLabel => Get(nameof(OutputDeliverySectionLabel));
    public string OutputDeliveryAdditionalLabel => Get(nameof(OutputDeliveryAdditionalLabel));
    public string OutputDeliveryAdditionalInBundleLabel => Get(nameof(OutputDeliveryAdditionalInBundleLabel));
    public string OutputDeliveryOutputLabel => Get("OutputLabel");
    public string OutputDeliveryEditOutputNameLabel => Get(nameof(OutputDeliveryEditOutputNameLabel));
    public string OutputDeliverySourcesLabel => Get(nameof(OutputDeliverySourcesLabel));
    public string OutputDeliverySourcesSummaryFormat => Get(nameof(OutputDeliverySourcesSummaryFormat));
    public string OutputDeliveryFolderNameLabel => Get(nameof(OutputDeliveryFolderNameLabel));
    public string OutputDeliveryParentLabel => Get(nameof(OutputDeliveryParentLabel));
    public string OutputDeliveryChooseParentLabel => Get(nameof(OutputDeliveryChooseParentLabel));
    public string OutputDeliveryEditBundleDestinationLabel => Get(nameof(OutputDeliveryEditBundleDestinationLabel));
    public string OutputDeliveryDoneEditingLabel => Get(nameof(OutputDeliveryDoneEditingLabel));
    public string OutputDeliveryDoneOutputNameLabel => Get(nameof(OutputDeliveryDoneOutputNameLabel));
    public string OutputDeliveryNameRestored => Get(nameof(OutputDeliveryNameRestored));
    public string OutputDeliveryConfirmLabel => Get("ContinueLabel");
    public string OutputDeliveryCancelLabel => Get("CancelLabel");
    public string OutputDeliveryReadySummary => Get(nameof(OutputDeliveryReadySummary));
    public string OutputDeliveryDestinationRequired => Get(nameof(OutputDeliveryDestinationRequired));
    public string OutputDeliveryStaleAcceptedSession => Get(nameof(OutputDeliveryStaleAcceptedSession));
}

#pragma warning restore CS1591
