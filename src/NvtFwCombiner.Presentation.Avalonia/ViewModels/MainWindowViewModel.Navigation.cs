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
        HasPageSelectedFiles(ShellPage.Merge) || HasPageSelectedFiles(ShellPage.Replace) ||
        HasPageSelectedFiles(ShellPage.HexEditor) ||
        Reports.SelectedReportFileName is not null;

    private bool HasPageSelectedFiles(ShellPage page)
    {
        return page == ShellPage.HexEditor
            ? LoadedHexEditorWorkspace?.HasSelectedFile == true
            : WorkflowSession.HasSelectedInputs(page);
    }

    private string ConfirmationFiles(ShellPage? page)
    {
        if (page is { } current)
        {
            return string.Join(", ", WorkflowSession.SelectedInputFileNames(current).Distinct(StringComparer.OrdinalIgnoreCase));
        }
        HexEditorWorkspaceViewModel? editor = LoadedHexEditorWorkspace;
        IEnumerable<string> names = WorkflowSession.SelectedInputFileNames(ShellPage.Merge)
            .Concat(WorkflowSession.SelectedInputFileNames(ShellPage.Replace))
            .Concat(editor?.HasSelectedFile == true ? [editor.SourceName] : [])
            .Concat(Reports.SelectedReportFileName is { } report ? [report] : []);
        string files = string.Join(", ", names.Distinct(StringComparer.OrdinalIgnoreCase));
        return editor?.HasUnsavedChanges == true ? $"{files} · {Text.Get("ExitUnsavedHexFact")}" : files;
    }

    private bool IsWorkflowPageVisible => IsMergeVisible || IsReplaceVisible;

    public bool IsDeviceContextVisible => RunSession.IsRunInProgress || IsWorkflowPageVisible;

    public bool IsCompositionActionRailVisible => IsWorkflowPageVisible && IsFreeOfBlockingSurface;

    public bool IsLatestOutputActionVisible =>
        IsCompositionActionRailVisible && BuildResult.HasLatestCommittedOutput;

    private bool IsOtherBlockingSurfaceOpen => Reports.IsReportModalOpen || IsNonReportBlockingSurfaceOpen;

    /// <summary>Whether a normal Settings close may return focus to its launcher.</summary>
    public bool CanRestoreSettingsFocus => !IsOtherBlockingSurfaceOpen;

    /// <summary>Whether a floating action may be used while the shell is active.</summary>
    public bool IsFreeOfBlockingSurface => !IsSettingsModalOpen && !IsOtherBlockingSurfaceOpen;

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

    private void NotifyWorkflowPresentationChanged(string propertyName, bool modalChanged)
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(propertyName));
        if (modalChanged)
        {
            NotifyCompositionActionRailVisibilityChanged();
        }
    }

    private void NotifyCompositionActionRailVisibilityChanged()
    {
        // The exit and Hex discard questions lie over Settings and leave it open.
        if (IsSettingsModalOpen && IsOtherBlockingSurfaceOpen && !Navigation.IsExitConfirmationOpen &&
            !Navigation.IsHexDiscardConfirmation)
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
        ShowSettings(() => Settings.SelectSectionCommand.Execute(
            Settings.IsVersionConfirmationOpen || Settings.HasRetentionReview || Settings.HasPendingRecoveryNotice
                ? SettingsSection.Version
                : SettingsSection.Preferences));
    }

    internal void OpenDiscoveredVersion()
    {
        ShowSettings(Settings.SelectDiscoveredVersion);
    }

    internal void ShowVersionRecovery()
    {
        Settings.PublishPendingRecoveryStatus();
        if (!Settings.HasUnsettledActivation) { return; }

        if (IsSettingsModalOpen) { Settings.SelectDiscoveredVersion(); }
        else { OpenDiscoveredVersion(); }
    }

    private void ShowSettings(Action selectSection)
    {
        if (!IsFreeOfBlockingSurface) { return; }

        _deferredState.EnsureSettings(RefreshSettingsState);
        selectSection();
        IsSettingsModalOpen = true;
        RecordDebugActivity(SystemActivityCodes.SettingsOpened, SystemActivityCategory.Navigation,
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
