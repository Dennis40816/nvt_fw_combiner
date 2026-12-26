using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using System.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public MessageCenterViewModel MessageCenter { get; }

    public bool HasMergeBuildBlocker => !Merge.CanBuildMerge &&
        (HasBuildBlocker(Merge.GeneralMergeAdmission, Merge.PrimaryBuildBlocker) || Merge.IncompleteMapping is not null);

    public string MergeBuildBlockerText => HasMergeBuildBlocker ? MergeBuildBlockerCard.AutomationText : string.Empty;

    public IssueCardViewModel MergeBuildBlockerCard => CreateBuildBlockerCard(
        Merge.BuildAvailability, Merge.MergeSlots, WorkflowInspectionOwner.Merge, Merge.SelectedMergeMode, Merge.GeneralMergeAdmission);

    public bool HasReplaceBuildBlocker => !Replace.CanBuildReplace &&
        HasBuildBlocker(admission: null, Replace.PrimaryBuildBlocker);

    public string ReplaceBuildBlockerText => HasReplaceBuildBlocker ? ReplaceBuildBlockerCard.AutomationText : string.Empty;

    public IssueCardViewModel ReplaceBuildBlockerCard => CreateBuildBlockerCard(
        Replace.BuildAvailability, Replace.ReplaceSlots, WorkflowInspectionOwner.Replace, Replace.SelectedReplaceMode, admission: null);

    private bool HasBuildBlocker(GeneralAuthoringAdmissionResult? admission, CapabilityActionBlocker? primary)
    {
        return IsGlobalBuildBlocked() || admission is { IsAdmitted: false } || primary is not null;
    }

    private IssueCardViewModel CreateBuildBlockerCard(CapabilityActionAvailability availability, IEnumerable<FirmwareSlotViewModel> slots,
        WorkflowInspectionOwner owner, string mode, GeneralAuthoringAdmissionResult? admission)
    {
        string ic = WorkflowSession.GetWorkflowPageIc(owner);
        bool paused = MessageCenter.IsRefreshInProgress;
        string global = !paused && MessageCenter.GlobalBuildBlocker is { } diagnostic
            ? MergeIssueText.SystemMessage(diagnostic, Text).Tooltip : MessageCenter.GlobalBuildBlockerText;
        return IssueCardViewModel.FromBuildAvailability(availability, slots, Text, IsGlobalBuildBlocked(), global,
            admission is { IsAdmitted: false, Issues.Count: > 0 }
                ? MergeIssueText.GeneralBlocker(admission, Text, Merge.Issues.LocationName, ic)
                : owner == WorkflowInspectionOwner.Merge && Merge.IncompleteMapping is { } row
                    ? new IssueMessage(Text.Get("MappingIncomplete"), $"{MergeIssueText.Mapping(row.Index, Text)} · {row.DisplayName}",
                        null, null, null, null, Text.Get("MappingIncompleteAction"), CompositionPlanningIssueCodes.GeneralMergeRangeInvalid)
                    : null,
            paused, $"{ic} · {WorkflowModeDisplayConverters.GetDisplayName(mode)}");
    }

    private bool IsGlobalBuildBlocked()
    {
        return MessageCenter.IsGlobalBuildBlocked;
    }

    private async Task RefreshRuntimeReadinessAfterPublicationAsync(CancellationToken cancellationToken)
    {
        await Merge.RefreshAbMergeActionReadinessAsync(cancellationToken);
        await Replace.RefreshCtrlRamActionReadinessAsync(cancellationToken);
        MessageCenterDiagnosticsChanged(catalogPublicationChanged: false);
    }

    private async Task ReloadRuntimeEnvironmentAndRefreshReadinessAsync(
        CancellationToken cancellationToken)
    {
        (bool succeeded, string errorMessage) =
            await MessageCenter.ReloadExternalEnvironmentAfterConfigurationAsync(cancellationToken);
        await RefreshRuntimeReadinessAfterPublicationAsync(cancellationToken);
        if (!succeeded)
        {
            throw new InvalidOperationException(errorMessage);
        }
    }

    private void MessageCenterDiagnosticsChanged(bool catalogPublicationChanged)
    {
        if (catalogPublicationChanged)
        {
            WorkflowSession.RefreshCanonicalCatalogState();
            NotifyCatalogWorkflowCommandStateChanged();
        }

        PresentationObserver.Invoke(() => RefreshCommandState(refreshReplaceReadiness: false));
    }

    private void NotifyBuildBlockerStateChanged()
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasMergeBuildBlocker)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(MergeBuildBlockerText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(MergeBuildBlockerCard)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReplaceBuildBlocker)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReplaceBuildBlockerText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReplaceBuildBlockerCard)));
    }

    private void MessageCenter_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(MessageCenter));
        if (e.PropertyName == nameof(MessageCenterViewModel.IsOpen))
        {
            NotifyCompositionActionRailVisibilityChanged();
        }

        if (e.PropertyName is nameof(MessageCenterViewModel.Text) or
            nameof(MessageCenterViewModel.GlobalBuildBlockerText))
        {
            OnPropertyChanged(nameof(MergeBuildBlockerText));
            OnPropertyChanged(nameof(ReplaceBuildBlockerText));
            OnPropertyChanged(nameof(MergeBuildBlockerCard));
            OnPropertyChanged(nameof(ReplaceBuildBlockerCard));
        }
    }
}
