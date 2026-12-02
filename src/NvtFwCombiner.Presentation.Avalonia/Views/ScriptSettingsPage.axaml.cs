using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Platform picking and accessible reordering for the optional catalog page.</summary>
public sealed partial class ScriptSettingsPage : UserControl
{
    private ScriptGlobalRowViewModel? _dragRow;
    private Point _dragOrigin;
    private bool _dragging;

    /// <summary>Creates the catalog page without selecting an adapter.</summary>
    public ScriptSettingsPage()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, Handle_OnPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, Handle_OnPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, Handle_OnPointerReleased, RoutingStrategies.Tunnel);
        AttachedToVisualTree += (_, _) => RefreshPickerAvailability();
        DataContextChanged += (_, _) => RefreshPickerAvailability();
    }

    private void RefreshPickerAvailability()
    {
        if (DataContext is ScriptSettingsViewModel vm)
        {
            vm.CanPickFile = TopLevel.GetTopLevel(this)?.StorageProvider.CanOpen == true;
        }
    }

    private async void Add_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ScriptSettingsViewModel vm || !vm.CanEdit)
        {
            return;
        }
        IReadOnlyList<IStorageFile> files = [];
        try
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
            {
                vm.ReportUnavailable();
                return;
            }
            files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = vm.Text.Add,
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(vm.Text.Script) { Patterns = ["*.py", "*.ps1"] }],
            });
            if (files.Count > 0 && IsEffectivelyVisible && ReferenceEquals(vm, DataContext))
            {
                if (files[0].TryGetLocalPath() is { } path)
                {
                    await vm.ImportAsync(files[0].Name, path);
                }
                else
                {
                    vm.ReportUnavailable();
                }
            }
        }
        catch (Exception)
        {
            vm.ReportUnavailable();
        }
        finally
        {
            foreach (IStorageFile file in files)
            {
                file.Dispose();
            }
        }
    }

    private static async void Remove_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ScriptGlobalRowViewModel row })
        {
            await row.Owner.RemoveGlobalAsync(row);
        }
    }

    private static async Task CommitTimeoutAsync(TextBox box)
    {
        if (box.DataContext is ScriptGlobalRowViewModel row)
        {
            await row.Owner.CommitTimeoutAsync(row);
        }
    }

    private static async void Timeout_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
        {
            await CommitTimeoutAsync(box);
        }
    }

    private static async void Timeout_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: ScriptGlobalRowViewModel row } box)
        {
            return;
        }
        if (e.Key == Key.Escape)
        {
            row.TimeoutText = row.SavedTimeout;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await CommitTimeoutAsync(box);
        }
    }

    private async void Handle_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not Button { DataContext: ScriptGlobalRowViewModel row } || e.KeyModifiers != KeyModifiers.Alt ||
            e.Key is not (Key.Up or Key.Down))
        {
            return;
        }
        e.Handled = true;
        await row.Owner.MoveAsync(row, row.Order + (e.Key == Key.Up ? -2 : 0));
        RestoreHandleFocus(row.Entry.Script);
    }

    private void Handle_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is not Visual source)
        {
            return;
        }
        Button? handle = source as Button ?? source.GetVisualAncestors().OfType<Button>().FirstOrDefault();
        if (handle is not { Name: "ScriptDragHandle", DataContext: ScriptGlobalRowViewModel row } ||
            !row.Owner.CanEdit || !e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
        {
            return;
        }
        _ = handle.Focus();
        _dragRow = row;
        _dragOrigin = e.GetPosition(this);
        _dragging = false;
        e.Pointer.Capture(handle);
        e.Handled = true;
    }

    private void Handle_OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragRow is null)
        {
            return;
        }
        Vector moved = e.GetPosition(this) - _dragOrigin;
        _dragging = _dragging || moved.Length > 4;
    }

    private async void Handle_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        ScriptGlobalRowViewModel? row = _dragRow;
        if (row is null)
        {
            return;
        }
        e.Handled = true;
        bool dragging = _dragging;
        _dragRow = null;
        _dragging = false;
        e.Pointer.Capture(null);
        if (!dragging)
        {
            return;
        }
        ListBoxItem? target = ScriptRows.GetVisualDescendants().OfType<ListBoxItem>().FirstOrDefault(item =>
            new Rect(item.Bounds.Size).Contains(e.GetPosition(item)));
        if (target?.DataContext is ScriptGlobalRowViewModel targetRow)
        {
            await row.Owner.MoveAsync(row, targetRow.Order - 1);
            RestoreHandleFocus(row.Entry.Script);
        }
    }

    private void Handle_OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _dragRow = null;
        _dragging = false;
    }

    private void RestoreHandleFocus(UserScriptIdentity script)
    {
        if (DataContext is not ScriptSettingsViewModel vm)
        {
            return;
        }
        ScriptGlobalRowViewModel? row = vm.Rows.FirstOrDefault(item => item.Entry.Script == script);
        if (row is null)
        {
            return;
        }
        ScriptRows.ScrollIntoView(row);
        Dispatcher.UIThread.Post(() =>
        {
            _ = ScriptRows.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
                ReferenceEquals(button.DataContext, row) && button.Name == "ScriptDragHandle")?.Focus(NavigationMethod.Directional);
        }, DispatcherPriority.Input);
    }
}
