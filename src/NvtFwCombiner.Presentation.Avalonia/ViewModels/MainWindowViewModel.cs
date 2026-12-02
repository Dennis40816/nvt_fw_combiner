namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>View model for the production-backed firmware desktop.</summary>
internal sealed partial class MainWindowViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public IcFileStatePresentationViewModel IcFiles { get; }
}

internal enum ShellPage
{
    Home,

    Merge,

    Replace,

    HexEditor,
}
