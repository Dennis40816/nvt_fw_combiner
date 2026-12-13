using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record ShellNavigationEntryViewModel(
    ShellPage Page,
    string Label,
    IRelayCommand<ShellPage> NavigateCommand,
    bool IsChevronVisible);
