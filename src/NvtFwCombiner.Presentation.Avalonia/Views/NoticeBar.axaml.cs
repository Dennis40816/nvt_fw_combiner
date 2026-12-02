using Avalonia.Controls;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>A shared non-blocking notice with explicit safe and accept actions.</summary>
public sealed partial class NoticeBar : UserControl
{
    /// <summary>Initializes the shared notice and restores focus after dismissal.</summary>
    public NoticeBar()
    {
        InitializeComponent();
        ModalInitialFocus.Register(this, () => SafeButton);
        KeyDown += OnNoticeKeyDown;
    }

    private void OnNoticeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is NoticeBarModel model &&
            model.DismissCommand.CanExecute(null))
        {
            model.DismissCommand.Execute(null);
            e.Handled = true;
        }
    }
}
