using Avalonia.Controls;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Shared read-only issue dialog over the shell modal overlay.</summary>
public sealed partial class IssueHexRangeModal : UserControl
{
    /// <summary>Creates the overlay and retains the invoking issue's focus.</summary>
    public IssueHexRangeModal()
    {
        InitializeComponent();
        MissingIcon.Content = IssueList.SeverityIcon(IssueListSeverity.Error);
        ModalInitialFocus.Register(this, () => CloseButton);
    }

    private void OnModalKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not IssueHexRangeViewModel model) { return; }
        e.Handled = true;
        model.CloseCommand.Execute(null);
    }
}
