using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record ShellNavigationEntryViewModel(
    ShellPage Page,
    string Label,
    IRelayCommand<ShellPage> NavigateCommand,
    bool IsChevronVisible)
{
    /// <summary>The last trail entry is the open page, so it is shown as plain text instead of a link.</summary>
    public bool IsCurrent => !IsChevronVisible;
}
