namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>View model for the production-backed firmware desktop.</summary>
internal sealed partial class MainWindowViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public IcFileStatePresentationViewModel IcFiles { get; }
    public IcFileEditorViewModel? IcFileEditor { get; }
    public bool CanEditIcFiles => IcFileEditor is not null;
}

internal enum ShellPage
{
    Home,

    Merge,

    Replace,

    HexEditor,
}
