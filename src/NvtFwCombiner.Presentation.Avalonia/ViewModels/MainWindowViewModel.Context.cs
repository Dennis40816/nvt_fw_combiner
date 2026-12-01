using System.ComponentModel;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    private void ApplySelectedPage(ShellPage page)
    {
        ShellPage previousPage = SelectedPage;
        PageActivationRollback rollback =
            WorkflowSession.CapturePageActivationRollback();
        bool pageChanged = SelectedPage != page;
        try
        {
            if (pageChanged)
            {
                WorkflowSession.ValidatePageActivation(page);
                WorkflowSession.RememberCurrentWorkflowContext();
                SelectedPage = page;
                WorkflowSession.ActivateWorkflowPageContext(page);
            }

            if (page is ShellPage.Merge or ShellPage.Replace)
            {
                bool wasWorkflowLoaded = WorkflowSession.IsWorkflowLoaded;
                WorkflowSession.EnsureWorkflowLoaded();
                if (!wasWorkflowLoaded)
                {
                    WorkflowSession.RefreshContextState();
                }
            }
        }
        catch
        {
            SelectedPage = previousPage;
            WorkflowSession.RestorePageActivation(previousPage, rollback, pageChanged);
            throw;
        }

        if (pageChanged)
        {
            BuildResult.Close();
            Merge.CancelAbDummyDpCommand.Execute(null);
            OnPropertyChanged(nameof(SelectedPage));
            OnPropertyChanged(nameof(IsDeviceContextVisible));
            OnPropertyChanged(nameof(IsCompositionActionRailVisible));
            OnPropertyChanged(nameof(IsLatestOutputActionVisible));
            WorkflowSession.PublishActiveNavigationContext();
        }

        OnPropertyChanged(nameof(IsHomeVisible));
        OnPropertyChanged(nameof(IsMergeVisible));
        OnPropertyChanged(nameof(IsReplaceVisible));
        OnPropertyChanged(nameof(IsHexEditorVisible));
        Navigation.UpdateState();
        NotifyHexEditorCommandStateChanged();
        if (pageChanged)
        {
            RecordDebugActivity(SystemActivityCodes.UserNavigated,
                SystemActivityCategory.Navigation, page.ToString());
        }
    }

    private bool CanRequestHexEditorSave()
    {
        return IsHexEditorVisible &&
               !HexEditorWorkspace.IsTextEntryFocused &&
               !HexEditorWorkspace.IsInlineEditActive &&
               HexEditorWorkspace.CanSave;
    }

    private void RequestHexEditorSave()
    {
        if (CanRequestHexEditorSave())
        {
            HexEditorWorkspace.RequestSaveCommand.Execute(null);
        }
    }

    private bool CanRequestHexEditorUndo()
    {
        return IsHexEditorVisible &&
               !HexEditorWorkspace.IsTextEntryFocused &&
               !HexEditorWorkspace.IsInlineEditActive &&
               HexEditorWorkspace.UndoCommand.CanExecute(null);
    }

    private void RequestHexEditorUndo()
    {
        if (CanRequestHexEditorUndo())
        {
            HexEditorWorkspace.UndoCommand.Execute(null);
        }
    }

    private bool CanRequestHexEditorRedo()
    {
        return IsHexEditorVisible &&
               !HexEditorWorkspace.IsTextEntryFocused &&
               !HexEditorWorkspace.IsInlineEditActive &&
               HexEditorWorkspace.RedoCommand.CanExecute(null);
    }

    private void RequestHexEditorRedo()
    {
        if (CanRequestHexEditorRedo())
        {
            HexEditorWorkspace.RedoCommand.Execute(null);
        }
    }

    private void HexEditorWorkspace_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HexEditorWorkspaceViewModel.IsInsertBytesPromptOpen) or
            nameof(HexEditorWorkspaceViewModel.IsSaveConfirmationOpen))
        {
            NotifyCompositionActionRailVisibilityChanged();
        }

        if (e.PropertyName is not (nameof(HexEditorWorkspaceViewModel.CanSave) or
            nameof(HexEditorWorkspaceViewModel.ChangeCount) or
            nameof(HexEditorWorkspaceViewModel.IsInlineEditActive) or
            nameof(HexEditorWorkspaceViewModel.IsTextEntryFocused)))
        {
            return;
        }

        NotifyHexEditorCommandStateChanged();
    }

    private void NotifyHexEditorCommandStateChanged()
    {
        RequestHexEditorSaveCommand.NotifyCanExecuteChanged();
        RequestHexEditorUndoCommand.NotifyCanExecuteChanged();
        RequestHexEditorRedoCommand.NotifyCanExecuteChanged();
    }

    private void RefreshCommandState(bool refreshReplaceReadiness = true)
    {
        Merge.NotifyCommandStateChanged();
        if (refreshReplaceReadiness)
        {
            Replace.NotifyCommandStateChanged();
        }
        else
        {
            Replace.NotifyCommandAvailabilityChanged();
        }
        RunSession.NotifyCommandStateChanged();
        Merge.PreviewMergeCommand.NotifyCanExecuteChanged();
        Merge.BuildMergeCommand.NotifyCanExecuteChanged();
        Reports.ShowReportCommand.NotifyCanExecuteChanged();
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsDeviceContextVisible)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(Merge.CanBuildMerge)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(Merge.MergeReadinessStatus)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasMergeBuildBlocker)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(MergeBuildBlockerText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(MergeBuildBlockerCard)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasReplaceBuildBlocker)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReplaceBuildBlockerText)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(ReplaceBuildBlockerCard)));
    }

}
