using Avalonia.Controls;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Confirms page navigation, application exit or discarding Hex edits on the shared safe-focus surface.</summary>
public sealed partial class NavigationClearConfirmationModal : UserControl
{
    /// <summary>Initializes the generated Avalonia view.</summary>
    public NavigationClearConfirmationModal()
    {
        InitializeComponent();
        ModalInitialFocus.Register(this, () => CancelButton);
    }

    private void NavigationClearConfirmationModal_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not ShellNavigationViewModel viewModel)
        {
            return;
        }

        viewModel.CancelNavigationClearCommand.Execute(null);
        e.Handled = true;
    }
}
