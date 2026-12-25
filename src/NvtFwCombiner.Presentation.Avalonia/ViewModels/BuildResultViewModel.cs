using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed class BuildResultViewModel : ObservableObject
{
    private readonly IFileRevealService _fileRevealService;
    private readonly Action<string?> _notifyFileRevealFailed;

    internal BuildResultViewModel(IFileRevealService fileRevealService, Action<string?> notifyFileRevealFailed)
    {
        ArgumentNullException.ThrowIfNull(fileRevealService);
        ArgumentNullException.ThrowIfNull(notifyFileRevealFailed);
        _fileRevealService = fileRevealService;
        _notifyFileRevealFailed = notifyFileRevealFailed;
        RevealOutputCommand = new RelayCommand(() => RevealFile(LatestCommittedOutputPath), () => HasLatestCommittedOutput);
    }

    public string LatestCommittedOutputPath { get; private set; } = string.Empty;

    /// <summary>True after this application session has committed at least one output BIN.</summary>
    public bool HasLatestCommittedOutput => !string.IsNullOrWhiteSpace(LatestCommittedOutputPath);

    public IRelayCommand RevealOutputCommand { get; }

    /// <summary>Keeps a committed output reachable from the latest-output shortcut without claiming Build completion.</summary>
    internal void RetainLatestCommittedOutput(string committedOutputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(committedOutputPath);
        LatestCommittedOutputPath = committedOutputPath;
        OnPropertyChanged(nameof(LatestCommittedOutputPath));
        OnPropertyChanged(nameof(HasLatestCommittedOutput));
        RevealOutputCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Keeps a Build's committed output and returns the file names to announce, or null while delivery is incomplete.</summary>
    internal string? RecordCompletedBuild(CompositionRunResult result, bool build)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!build || !result.Succeeded || string.IsNullOrWhiteSpace(result.CommittedOutputId))
        {
            return null;
        }

        RetainLatestCommittedOutput(result.CommittedOutputId);
        if (!result.IsDeliveryComplete)
        {
            return null;
        }

        CompositionDeliveryArtifact? additional = result.DeliveryArtifacts.SingleOrDefault(
            static file => file.Role == CompositionOutputBundleCommitArtifact.AdditionalDeliveryRole);
        string outputName = Path.GetFileName(result.CommittedOutputId);
        return additional is null ? outputName : outputName + Environment.NewLine + additional.OutputFileName;
    }

    internal void RevealFile(string? filePath)
    {
        if (!_fileRevealService.TryRevealFile(filePath))
        {
            _notifyFileRevealFailed(filePath);
        }
    }
}
