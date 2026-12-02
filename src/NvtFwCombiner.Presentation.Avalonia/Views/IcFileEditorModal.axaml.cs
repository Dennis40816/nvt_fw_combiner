using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

internal sealed partial class IcFileEditorModal : UserControl
{
    private IcFileEditorViewModel? _owner;
    private IInputElement? _returnFocus;
    private IInputElement? _confirmationFocus;

    public IcFileEditorModal()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => ObserveOwner();
        DetachedFromVisualTree += (_, _) => StopObserving();
        DataContextChanged += (_, _) => ObserveOwner();
    }

    private void ObserveOwner()
    {
        StopObserving();
        if (VisualRoot is null || DataContext is not IcFileEditorViewModel owner)
        {
            return;
        }
        _owner = owner;
        owner.Activate();
        owner.FocusFieldRequested += FocusField;
        owner.PropertyChanged += OwnerChanged;
        if (owner.IsOpen)
        {
            EnterModal();
        }
    }

    private void StopObserving()
    {
        if (_owner is not null)
        {
            _owner.FocusFieldRequested -= FocusField;
            _owner.PropertyChanged -= OwnerChanged;
            _owner.Deactivate();
            _owner = null;
        }
    }

    private void OwnerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_owner is null)
        {
            return;
        }
        if (e.PropertyName is nameof(IcFileEditorViewModel.Files) or nameof(IcFileEditorViewModel.OpenedIcId))
        {
            SynchronizeSelection();
        }
        if (e.PropertyName == nameof(IcFileEditorViewModel.IsOpen))
        {
            if (_owner.IsOpen)
            {
                EnterModal();
            }
            else
            {
                Dispatcher.UIThread.Post(RestoreOutsideFocus, DispatcherPriority.Input);
            }
        }
        if (e.PropertyName == nameof(IcFileEditorViewModel.IsConfirmationOpen))
        {
            if (_owner.IsConfirmationOpen)
            {
                _confirmationFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
                Dispatcher.UIThread.Post(() => _ = CancelButton.Focus(), DispatcherPriority.Input);
            }
            else
            {
                IInputElement? returnFocus = _confirmationFocus;
                Dispatcher.UIThread.Post(() =>
                {
                    if (_owner is { IsOpen: true, IsConfirmationOpen: false } && returnFocus?.Focus() != true)
                    {
                        _ = CloseButton.Focus();
                    }
                }, DispatcherPriority.Input);
            }
        }
    }

    private void RestoreOutsideFocus()
    {
        if (_owner is not { IsOpen: false } || _returnFocus?.Focus() == true)
        {
            return;
        }
        SettingsModal? settings = this.GetVisualAncestors().OfType<SettingsModal>().FirstOrDefault();
        Button? entry = settings?.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => button.Name == "IcFilesEntry" && button.IsEffectivelyVisible);
        _ = entry?.Focus();
    }

    private void EnterModal()
    {
        _returnFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        Dispatcher.UIThread.Post(() => _ = CloseButton.Focus(), DispatcherPriority.Input);
    }

    private void IcFileEditorModal_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_owner is not { IsOpen: true } || e.Key != Key.Escape)
        {
            return;
        }
        if (_owner.IsConfirmationOpen)
        {
            _owner.CancelConfirmationCommand.Execute(null);
        }
        else
        {
            _owner.CloseCommand.Execute(null);
        }
        e.Handled = true;
    }

    private async void FileSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_owner is null || FileList.SelectedItem is not IcEditorFile file)
        {
            return;
        }
        await _owner.SelectFileAsync(file.Id);
        SynchronizeSelection();
    }

    private void SynchronizeSelection()
    {
        FileList.SelectedItem = _owner?.Files.FirstOrDefault(file => file.Id == _owner.OpenedIcId);
    }

    private void IssueSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_owner is not null && IssueList.SelectedItem is IcEditorIssue issue)
        {
            _owner.FocusIssueCommand.Execute(issue);
        }
    }

    private void FocusField(object? sender, string id)
    {
        if (_owner is null)
        {
            return;
        }
        IcEditorField? root = _owner.RootFields.FirstOrDefault(field => field.Id == id);
        if (root is not null)
        {
            RootList.ScrollIntoView(root);
        }
        else if (_owner.SelectedTab?.Rows.FirstOrDefault(row => row.Fields.Any(field => field.Id == id)) is { } row)
        {
            FieldRows.UpdateLayout();
            FieldRows.ScrollIntoView(row);
        }
        Dispatcher.UIThread.Post(() =>
        {
            UpdateLayout();
            _ = this.GetVisualDescendants().OfType<IcEditorFieldControl>()
                .FirstOrDefault(control => control.DataContext is IcEditorField field && field.Id == id)?.FocusEditor();
        }, DispatcherPriority.Background);
    }
}
