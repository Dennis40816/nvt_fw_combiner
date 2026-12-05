namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public ReplacePresentationViewModel Replace { get; }

    public MergeIssueProjection IssueProjection => IsReplaceVisible ? Replace.Issues.Projection : Merge.Issues.Projection;

    private void Replace_OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(Replace)));
        if (e.PropertyName is nameof(ReplacePresentationViewModel.IsReplaceSelectionModalOpen) or
            nameof(ReplacePresentationViewModel.IsCtrlRamFirmwareVersionModalOpen))
        {
            NotifyCompositionActionRailVisibilityChanged();
        }
    }


}
