using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    [ObservableProperty]
    public partial bool IsSettingsModalOpen { get; private set; }

    public ShellNavigationViewModel Navigation { get; }

    internal bool HasSelectedFiles =>
        WorkflowSession.HasSelectedInputs(ShellPage.Merge) ||
        WorkflowSession.HasSelectedInputs(ShellPage.Replace) ||
        LoadedHexEditorWorkspace?.HasSelectedFile == true ||
        Reports.HasSelectedReportFile;

    private bool HasPageSelectedFiles(ShellPage page)
    {
        return page == ShellPage.HexEditor
            ? LoadedHexEditorWorkspace?.HasSelectedFile == true
            : WorkflowSession.HasSelectedInputs(page);
    }

    public bool IsDeviceContextVisible => RunSession.IsRunInProgress ||
        SelectedPage is ShellPage.Merge or ShellPage.Replace;

    public bool IsCompositionActionRailVisible =>
        (SelectedPage is ShellPage.Merge or ShellPage.Replace) && !IsBlockingSurfaceOpen;

    public bool IsLatestOutputActionVisible =>
        IsCompositionActionRailVisible && BuildResult.HasLatestCommittedOutput;

    /// <summary>Whether a normal Settings close may return focus to its launcher.</summary>
    public bool CanRestoreSettingsFocus => !IsOtherBlockingSurfaceOpen;

    private bool IsBlockingSurfaceOpen =>
        IsSettingsModalOpen || IsOtherBlockingSurfaceOpen;

    /// <summary>Whether no blocking surface covers the shell, so a floating action may be used.</summary>
    public bool IsFreeOfBlockingSurface => !IsBlockingSurfaceOpen;

    private bool IsOtherBlockingSurfaceOpen => Reports.IsReportModalOpen || IsNonReportBlockingSurfaceOpen;

    private bool IsNonReportBlockingSurfaceOpen => OutputDelivery.IsOpen ||
        Replace.IsReplaceSelectionModalOpen ||
        Replace.IsCtrlRamFirmwareVersionModalOpen ||
        WorkflowSession.IsWorkflowContextModalOpen ||
        Navigation.IsNavigationClearConfirmationOpen ||
        MessageCenter.IsOpen ||
        Merge.Issues.IsPageDialogOpen || Replace.Issues.Projection.IsHexDialogOpen ||
        LoadedHexEditorWorkspace?.IsInsertBytesPromptOpen == true ||
        LoadedHexEditorWorkspace?.IsSaveConfirmationOpen == true;

    private void MainWindowViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsSettingsModalOpen))
        {
            NotifyCompositionActionRailVisibilityChanged();
        }
    }

    private void NotifyCompositionActionRailVisibilityChanged()
    {
        if (IsSettingsModalOpen && IsOtherBlockingSurfaceOpen && !Navigation.IsExitConfirmationOpen)
        {
            IsSettingsModalOpen = false;
        }

        Reports.IsOtherModalOpen = IsSettingsModalOpen || IsNonReportBlockingSurfaceOpen;
        OnPropertyChanged(nameof(IsFreeOfBlockingSurface));
        OnPropertyChanged(nameof(IsCompositionActionRailVisible));
        OnPropertyChanged(nameof(IsLatestOutputActionVisible));
    }

    private void OpenSettings()
    {
        if (IsBlockingSurfaceOpen)
        {
            return;
        }

        _deferredState.EnsureSettings(RefreshSettingsState);
        Settings.SelectSectionCommand.Execute(
            Settings.IsVersionConfirmationOpen || Settings.HasRetentionReview
                ? SettingsSection.Version
                : SettingsSection.Preferences);
        IsSettingsModalOpen = true;
        RecordDebugActivity(
            SystemActivityCodes.SettingsOpened,
            SystemActivityCategory.Navigation,
            Settings.SelectedSection.ToString());
    }

    private void CloseSettings()
    {
        if (Settings.RequestSettingsClose())
        {
            IsSettingsModalOpen = false;
        }
    }

    private void Settings_EventBufferFormatCloseAccepted(object? sender, EventArgs e)
    {
        IsSettingsModalOpen = false;
    }

    private string PageLabel(ShellPage page)
    {
        return page switch
        {
            ShellPage.Home => Text.HomeLabel,
            ShellPage.Merge => Merge.MergePreview.Title,
            ShellPage.Replace => Replace.ReplacePreview.Title,
            ShellPage.HexEditor => Text.HexEditorTitle,
            _ => page.ToString(),
        };
    }
}
