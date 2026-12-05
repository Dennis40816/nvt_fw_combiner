namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergeIssuePresentationViewModel
{
    internal bool IsPageDialogOpen =>
        _merge.IsAbSameTpConflictPromptOpen ||
        _merge.IsAbDummyDpPromptOpen ||
        Projection.IsHexDialogOpen;

    internal void OnPageLeaving()
    {
        Projection.CloseHex();
        _merge.CancelAbDummyDpCommand.Execute(null);
    }
}
