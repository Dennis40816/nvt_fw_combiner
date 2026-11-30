// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public ShellLanguage Language { get; private init; }

    public string ProductTitle { get; private init; } = "NVT FW Combiner";

    public string HomeLabel { get; private init; } = string.Empty;

    public string CatalogLoadingTitle { get; private init; } = string.Empty;

    public string CatalogLoadingDetail { get; private init; } = string.Empty;

    public string CatalogMaterializingDetail { get; private init; } = string.Empty;

    public string CatalogApplyingDetail { get; private init; } = string.Empty;

    public string CatalogLoadingFailedTitle { get; private init; } = string.Empty;

    public string CatalogLoadingFailedDetail { get; private init; } = string.Empty;

    public string RetryLabel { get; private init; } = string.Empty;

    public string CancelStartupLabel { get; private init; } = string.Empty;

    public string PreloadStatusTitle { get; private init; } = string.Empty;

    public string PreloadHistoryTitle { get; private init; } = string.Empty;

    public string PreloadReportTitle { get; private init; } = string.Empty;

    public string PreloadExternalEnvironmentTitle { get; private init; } = string.Empty;

    public string PreloadViewsTitle { get; private init; } = string.Empty;

    public string PreloadPendingDetail { get; private init; } = string.Empty;

    public string PreloadBlockedDetail { get; private init; } = string.Empty;

    public string PreloadRunningDetail { get; private init; } = string.Empty;

    public string PreloadSucceededDetail { get; private init; } = string.Empty;

    public string PreloadFailedDetail { get; private init; } = string.Empty;

    public string PreloadSkippedDetail { get; private init; } = string.Empty;

    public string PreloadCancelledDetail { get; private init; } = string.Empty;

    public string SkipPreloadLabel { get; private init; } = string.Empty;

    public string CancelPreloadLabel { get; private init; } = string.Empty;

    public string LocalStateSaveFailedTitle { get; private init; } = string.Empty;

    public string LocalStateSaveFailedDetailFormat { get; private init; } = string.Empty;

    public string LocalStateSaveAccessDeniedReason { get; private init; } = string.Empty;

    public string LocalStateSaveStorageFullReason { get; private init; } = string.Empty;

    public string LocalStateSaveFileInUseReason { get; private init; } = string.Empty;

    public string LocalStateSaveTooLargeReason { get; private init; } = string.Empty;

    public string LocalStateSaveUnexpectedReason { get; private init; } = string.Empty;

    public string LocalStateSaveRedirectedReason { get; private init; } = string.Empty;

    public string LocalStateSaveRedirectedHelp => SelectLanguage(
        "(usually when NFC is launched from another packaged app)",
        "（通常是從其他已封裝的 app 啟動 NFC）");

    public string LocalStateSaveDiagnosticFormat { get; private init; } = string.Empty;

    public string LocalStateSaveRetryUnavailableReason { get; private init; } = string.Empty;

    public string LocalStateReportHistoryLabel { get; private init; } = string.Empty;

    public string LocalStatePreferencesLabel { get; private init; } = string.Empty;

    public string WorkspaceTitle { get; private init; } = string.Empty;

    public string WorkspaceSummary { get; private init; } = string.Empty;

    public string BuildActionLabel { get; private init; } = string.Empty;

    public string PreviewRunProgressAccessibleLabel { get; private init; } = string.Empty;

    public string BuildRunProgressAccessibleLabel { get; private init; } = string.Empty;

    public string DeviceContextTitle { get; private init; } = string.Empty;

    public string IcLabel { get; private init; } = string.Empty;

    public string NumberLabel { get; private init; } = string.Empty;

    public string DeviceContextStatus { get; private init; } = string.Empty;

    public PlanningCardText SettingsPreview { get; private init; } = EmptyPlanningCard;

    public PlanningCardText MergePreview { get; private init; } = EmptyPlanningCard;

    public PlanningCardText ReplacePreview { get; private init; } = EmptyPlanningCard;

    public string InitialRunTitle { get; private init; } = string.Empty;

    public string InitialRunDetail { get; private init; } = string.Empty;

    public string NoOutputLabel { get; private init; } = string.Empty;

    public string WaitingForRequiredInputsLabel { get; private init; } = string.Empty;

    public string WorkflowKicker { get; private init; } = string.Empty;

    public string NavigationClearTitle { get; private init; } = string.Empty;

    public string NavigationClearDetail { get; private init; } = string.Empty;

    public string NavigationClearConfirmLabel { get; private init; } = string.Empty;

    public string NavigationClearCancelLabel { get; private init; } = string.Empty;

    public string OpenLabel { get; private init; } = string.Empty;

    public string LoadJsonLabel { get; private init; } = string.Empty;

    public string LoadJsonTooltip { get; private init; } = string.Empty;

    public string BackTooltip { get; private init; } = string.Empty;

    public string ModeLabel { get; private init; } = string.Empty;

    public string TargetsLabel { get; private init; } = string.Empty;

    public string OutputDeliveryTitle { get; private init; } = string.Empty;

    public string OutputDeliverySummary { get; private init; } = string.Empty;

    public string OutputDeliveryBundleLabel { get; private init; } = string.Empty;

    public string OutputDeliverySectionLabel { get; private init; } = string.Empty;

    public string OutputDeliveryAdditionalLabel { get; private init; } = string.Empty;

    public string OutputDeliveryAdditionalInBundleLabel { get; private init; } = string.Empty;

    public string OutputDeliveryOutputLabel { get; private init; } = string.Empty;

    public string OutputDeliveryEditOutputNameLabel { get; private init; } = string.Empty;

    public string OutputDeliverySourcesLabel { get; private init; } = string.Empty;

    public string OutputDeliverySourcesSummaryFormat { get; private init; } = string.Empty;

    public string OutputDeliveryFolderNameLabel { get; private init; } = string.Empty;

    public string OutputDeliveryParentLabel { get; private init; } = string.Empty;

    public string OutputDeliveryChooseParentLabel { get; private init; } = string.Empty;

    public string OutputDeliveryEditBundleDestinationLabel { get; private init; } = string.Empty;

    public string OutputDeliveryDoneEditingLabel { get; private init; } = string.Empty;

    public string OutputDeliveryDoneOutputNameLabel { get; private init; } = string.Empty;

    public string OutputDeliveryNameRestored { get; private init; } = string.Empty;

    public string OutputDeliveryConfirmLabel { get; private init; } = string.Empty;

    public string OutputDeliveryCancelLabel { get; private init; } = string.Empty;

    public string OutputDeliveryReadySummary { get; private init; } = string.Empty;

    public string OutputDeliveryDestinationRequired { get; private init; } = string.Empty;

    public string OutputDeliveryStaleAcceptedSession { get; private init; } = string.Empty;
}

#pragma warning restore CS1591
