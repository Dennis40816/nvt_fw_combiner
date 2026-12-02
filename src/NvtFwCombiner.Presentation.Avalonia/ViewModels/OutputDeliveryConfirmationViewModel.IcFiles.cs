using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class OutputDeliveryConfirmationViewModel
{
    private IcFileState? _icFileState;

    internal IcFileStatePresentationViewModel? IcFiles { get; set; }

    public IcFileTextResources IcFileText => new(Text.Language);

    public bool IsIcFileModified => _icFileState?.IsUserModified == true;

    public IReadOnlyList<IcFileChangeRow> IcFileChanges => IsIcFileModified && _icFileState is { } state
        ? [.. state.Changes.Select(IcFileChangeRow.From)] : [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsIcFileChanges))]
    public partial bool AreIcFileChangesExpanded { get; set; }

    public bool ShowsIcFileChanges => IsIcFileModified && AreIcFileChangesExpanded;

    private void CaptureIcFileState()
    {
        _icFileState = Confirmation is { } summary ? IcFiles?.CaptureState(summary.IcId) : null;
    }

    private void RefreshIcFileState()
    {
        if (!IsIcFileModified) { AreIcFileChangesExpanded = false; }
        OnPropertyChanged(nameof(IcFileText));
        OnPropertyChanged(nameof(IsIcFileModified));
        OnPropertyChanged(nameof(IcFileChanges));
        OnPropertyChanged(nameof(ShowsIcFileChanges));
    }
}
