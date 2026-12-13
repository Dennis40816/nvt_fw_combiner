using Avalonia.Controls;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Resolves two existing AB TP selections before explicit linked authoring begins.</summary>
public sealed partial class AbSameTpConflictModal : UserControl
{
    /// <summary>Initializes the generated Avalonia view.</summary>
    public AbSameTpConflictModal()
    {
        InitializeComponent();
        ModalInitialFocus.Register(this, () => CancelButton);
    }

    private void AbSameTpConflictModal_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not MergePresentationViewModel viewModel)
        {
            return;
        }

        viewModel.CancelAbSameTpConflictCommand.Execute(null);
        e.Handled = true;
    }
}
