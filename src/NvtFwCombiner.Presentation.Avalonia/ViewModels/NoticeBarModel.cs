using System.Windows.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Display-only content and explicit actions for the shared inline notice.</summary>
internal sealed record NoticeBarModel(
    string Title,
    string Detail,
    string FileLabel,
    string FileName,
    string CurrentLabel,
    string CurrentValue,
    string DetectedLabel,
    string DetectedValue,
    string DetectedContext,
    string SafeLabel,
    ICommand DismissCommand,
    string AcceptLabel,
    ICommand AcceptCommand);
