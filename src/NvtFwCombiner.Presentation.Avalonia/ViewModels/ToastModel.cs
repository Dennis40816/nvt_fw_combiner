using System.Windows.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Display-only content of one shell toast. Without actions the toast is passive.</summary>
internal sealed record ToastModel(string Title, string Detail, ToastActions? Actions = null, string? Diagnostic = null)
{
    public string AccessibleName => Title.EndsWith('.') || Title.EndsWith('。') ? $"{Title} {Detail}" : $"{Title}. {Detail}";
}

/// <summary>The compared values and the two explicit choices of a toast that waits for the user.</summary>
internal sealed record ToastActions(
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
