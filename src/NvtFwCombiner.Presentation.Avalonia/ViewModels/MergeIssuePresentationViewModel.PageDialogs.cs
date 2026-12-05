namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergeIssuePresentationViewModel
{
    internal bool IsPageDialogOpen =>
        _merge?.IsAbSameTpConflictPromptOpen == true ||
        _merge?.IsAbDummyDpPromptOpen == true ||
        Projection.IsHexDialogOpen;

    internal void OnPageLeaving()
    {
        Projection.CloseHex();
        _merge?.CancelAbDummyDpCommand.Execute(null);
    }
}
