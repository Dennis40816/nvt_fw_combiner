namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public ReplacePresentationViewModel Replace { get; }

    public MergeIssueProjection IssueProjection => IsReplaceVisible ? Replace.Issues.Projection : Merge.Issues.Projection;

    private void Replace_OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        NotifyWorkflowPresentationChanged(nameof(Replace), e.PropertyName is
            nameof(ReplacePresentationViewModel.IsReplaceSelectionModalOpen) or
            nameof(ReplacePresentationViewModel.IsCtrlRamFirmwareVersionModalOpen));
    }
}
