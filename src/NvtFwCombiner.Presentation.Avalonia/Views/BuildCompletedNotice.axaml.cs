using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Shows committed Build outputs inline without taking keyboard focus.</summary>
public sealed partial class BuildCompletedNotice : UserControl
{
    /// <summary>Initializes the successful Build notice.</summary>
    public BuildCompletedNotice()
    {
        InitializeComponent();
    }

    // Click runs before the command, so look at the result after the command has run.
    private void DismissingButton_OnClick(object? sender, RoutedEventArgs e)
    {
        // Only a keyboard dismissal draws the focus ring on Build.
        NavigationMethod method = sender is Button button && button.Classes.Contains(":focus-visible")
            ? NavigationMethod.Tab
            : NavigationMethod.Pointer;
        Dispatcher.UIThread.Post(() => FocusBuildWhenClosed(method), DispatcherPriority.Input);
    }

    private void FocusBuildWhenClosed(NavigationMethod method)
    {
        if (DataContext is MainWindowViewModel { BuildResult.IsOpen: false } &&
            TopLevel.GetTopLevel(this) is { } topLevel)
        {
            _ = topLevel.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(static button => button.Name == "BuildButton" &&
                    button.GetVisualAncestors().OfType<BuildActions>().Any() &&
                    button.IsEffectivelyVisible)
                ?.Focus(method);
        }
    }
}
