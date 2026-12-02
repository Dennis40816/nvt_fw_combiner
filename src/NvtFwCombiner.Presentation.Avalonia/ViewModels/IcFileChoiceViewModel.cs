using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>One display identity; only the published state decides its modification mark.</summary>
internal sealed class IcFileChoiceViewModel(string icId) : ObservableObject
{
    public string IcId { get; } = icId;

    public bool IsUserModified => State?.IsUserModified == true;

    public string ModifiedLabel { get; private set; } = string.Empty;

    public string AccessibleName => IsUserModified ? $"{IcId}, {ModifiedLabel}" : IcId;

    internal IcFileState? State { get; private set; }

    public override string ToString()
    {
        return IcId;
    }

    internal void Update(IcFileState? state, IcFileTextResources text)
    {
        State = state;
        ModifiedLabel = text.Modified;
        OnPropertyChanged(nameof(IsUserModified));
        OnPropertyChanged(nameof(ModifiedLabel));
        OnPropertyChanged(nameof(AccessibleName));
    }
}
