using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>The one shell toast. A toast with actions takes focus on its safe action and closes with Escape.</summary>
public sealed partial class ToastCard : UserControl
{
    /// <summary>Initializes the toast and restores focus after a toast with actions closes.</summary>
    public ToastCard()
    {
        InitializeComponent();
        ModalInitialFocus.Register(this, () => DataContext is ToastModel { Actions: not null }
            ? this.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == "SafeButton")
            : null);
        KeyDown += OnToastKeyDown;
    }

    private void OnToastKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is ToastModel { Actions: { } actions } &&
            actions.DismissCommand.CanExecute(null))
        {
            actions.DismissCommand.Execute(null);
            e.Handled = true;
        }
    }
}
