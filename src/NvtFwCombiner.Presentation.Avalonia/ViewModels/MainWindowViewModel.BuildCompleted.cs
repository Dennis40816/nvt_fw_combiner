using System.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public BuildResultViewModel BuildResult { get; }

    internal bool TryShowBuildCompleted(CompositionRunResult result, bool build)
    {
        return BuildResult.TryShow(result, build);
    }

    // A mode change makes the Build notice stale before the new mode publishes its context.
    private void CloseBuildNoticeThen(Action applyModeContext)
    {
        BuildResult.Close();
        applyModeContext();
    }

    internal void NotifyFileRevealFailed()
    {
        Reports.SetShellToast(Text.FileRevealFailedTitle, Text.FileRevealFailedDetail);
    }

    private void RevealFile(string? filePath)
    {
        if (!_fileRevealService.TryRevealFile(filePath))
        {
            NotifyFileRevealFailed();
        }
    }

    private void BuildResult_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BuildResultViewModel.HasLatestCommittedOutput) or nameof(BuildResultViewModel.IsOpen))
        {
            NotifyCompositionActionRailVisibilityChanged();
        }
    }
}
