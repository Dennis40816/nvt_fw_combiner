using System.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public BuildResultViewModel BuildResult { get; }

    internal bool TryShowBuildCompleted(CompositionRunResult result, bool build)
    {
        if (BuildResult.RecordCompletedBuild(result, build) is not { } outputNames)
        {
            return false;
        }

        Reports.SetShellToast(Text.BuildCompletedTitle, outputNames);
        return true;
    }

    internal void NotifyFileRevealFailed(string? filePath)
    {
        string fileName = string.IsNullOrWhiteSpace(filePath) ? string.Empty : Path.GetFileName(filePath);
        Reports.SetShellToast(Text.FileRevealFailedTitle, Text.FormatFileRevealFailedDetail(fileName),
            reportLoadFailureReason: null, diagnostic: filePath);
    }

    private void BuildResult_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuildResultViewModel.HasLatestCommittedOutput))
        {
            NotifyCompositionActionRailVisibilityChanged();
        }
    }
}
