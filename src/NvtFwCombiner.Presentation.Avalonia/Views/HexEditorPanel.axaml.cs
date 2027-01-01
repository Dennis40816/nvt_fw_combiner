using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Standalone raw-BIN utility surface with a bounded hexadecimal document viewport.</summary>
public sealed partial class HexEditorPanel : UserControl
{
    private readonly MenuItem _contextDeleteByte = new();
    private readonly MenuItem _contextEdit = new();
    private readonly MenuItem _contextInsertAfter = new();
    private readonly MenuItem _contextInsertBefore = new();
    private readonly MenuItem _contextInsertManyAfter = new();
    private readonly MenuItem _contextInsertManyBefore = new();
    private readonly MenuItem _contextSetToFf = new();
    private readonly MenuItem _contextSetToZero = new();
    private readonly ContextMenu _hexByteContextMenu;
    private readonly MenuItem _structuralGoToEnd = new();
    private readonly MenuItem _structuralGoToStart = new();
    private readonly ContextMenu _structuralBlockContextMenu;
    private long? _contextAddress;
    private bool _isDocumentScrollQueued;
    private TopLevel? _layoutTopLevel;
    private int _pendingDocumentScrollRow;
    private long _pickerContextGeneration;

    internal Func<IStorageProvider, string, Task<string?>> PickFirmwareFileAsync { get; init; } =
        FirmwareFilePickerDialogs.PickFirmwareBinOpenFileAsync;

    /// <summary>Initializes the raw-BIN utility panel and its shared low-cost byte context menu.</summary>
    public HexEditorPanel()
    {
        InitializeComponent();

        _contextEdit.Click += ContextEdit_OnClick;
        _hexByteContextMenu = new ContextMenu()
        {
            Items =
            {
                _contextEdit, new Separator(),
                _contextInsertBefore, _contextInsertAfter, _contextInsertManyBefore, _contextInsertManyAfter,
                _contextDeleteByte, new Separator(), _contextSetToZero, _contextSetToFf,
            },
        };
        _structuralBlockContextMenu = new ContextMenu { Items = { _structuralGoToStart, _structuralGoToEnd } };
        HexViewport.InteractionRequested += HexViewport_OnInteractionRequested;
        AddHandler(KeyDownEvent, HexEditorPanel_OnKeyDown, RoutingStrategies.Tunnel);
        AttachedToVisualTree += HexEditorPanel_OnAttachedToVisualTree;
        DetachedFromVisualTree += HexEditorPanel_OnDetachedFromVisualTree;
        DataContextChanged += (_, _) => _pickerContextGeneration++;
        SizeChanged += HexEditorPanel_OnSizeChanged;
    }

    private void HexEditorPanel_OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _pickerContextGeneration++;
        _layoutTopLevel = TopLevel.GetTopLevel(this);
        if (_layoutTopLevel is { } layoutTopLevel)
        {
            layoutTopLevel.SizeChanged += HexEditorPanel_OnSizeChanged;
        }

        QueueViewportLayout();
    }

    private void HexEditorPanel_OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _pickerContextGeneration++;
        if (_layoutTopLevel is { } layoutTopLevel)
        {
            layoutTopLevel.SizeChanged -= HexEditorPanel_OnSizeChanged;
            _layoutTopLevel = null;
        }
    }

    private void HexEditorPanel_OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        QueueViewportLayout();
    }

    private void QueueViewportLayout()
    {
        Dispatcher.UIThread.Post(UpdateViewportLayout, DispatcherPriority.Render);
    }

    private void UpdateViewportLayout()
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel ||
            _layoutTopLevel is null ||
            HexDocumentSurface.TranslatePoint(default, _layoutTopLevel) is not Point origin)
        {
            return;
        }

        const double bottomMargin = 18;
        viewModel.SetViewportHeight(_layoutTopLevel.ClientSize.Height - origin.Y - bottomMargin);
    }

    private void HexEditorPanel_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Control ||
            DataContext is not HexEditorWorkspaceViewModel { HasDocument: true } viewModel)
        {
            return;
        }

        if (e.Key is Key.F or Key.G)
        {
            _ = CompleteInlineEdit(viewModel, commit: true);
            FocusAndSelectAll(e.Key == Key.F ? AsciiSearchTextBox : GoToAddressTextBox);
            e.Handled = true;
        }
    }

    private static void FocusAndSelectAll(TextBox target)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _ = target.Focus();
            target.SelectAll();
        }, DispatcherPriority.Input);
    }

    private void GoToAddressTextBox_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is HexEditorWorkspaceViewModel viewModel)
        {
            viewModel.GoToCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void AsciiSearchTextBox_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is HexEditorWorkspaceViewModel viewModel)
        {
            viewModel.FindAsciiCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OpenHexEditorSourceButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, OpenSourceAsync);
    }

    private async Task OpenSourceAsync()
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel ||
            TopLevel.GetTopLevel(this)?.StorageProvider is not { } storageProvider)
        {
            return;
        }

        long contextGeneration = _pickerContextGeneration;
        long selectionGeneration = viewModel.BeginSourceSelection();
        string? sourcePath = await PickFirmwareFileAsync(storageProvider, "Open BIN in Hex Editor");
        if (!string.IsNullOrWhiteSpace(sourcePath) && contextGeneration == _pickerContextGeneration)
        {
            await viewModel.LoadFromSelectionAsync(selectionGeneration, sourcePath);
        }
    }

    private void HexEditorSourceDrop_OnDragOver(object? sender, DragEventArgs e)
    {
        DropZoneDragState.SetActive(sender, DropZoneDragState.ApplyFileDropEffect(e));
    }

    private void HexEditorSourceDrop_OnDragLeave(object? sender, DragEventArgs e)
    {
        DropZoneDragState.SetActive(sender, isActive: false);
    }

    private void HexEditorSourceDrop_OnDrop(object? sender, DragEventArgs e)
    {
        UiEvents.Run(this, () => DropSourceAsync(sender, e));
    }

    private async Task DropSourceAsync(object? sender, DragEventArgs e)
    {
        DropZoneDragState.SetActive(sender, isActive: false);
        if (DataContext is not HexEditorWorkspaceViewModel viewModel)
        {
            return;
        }

        if (DropZoneDragState.GetSingleLocalFile(e, ShellViewModelLocator.Find(this)) is { } path)
        {
            await viewModel.LoadFromSelectionAsync(viewModel.BeginSourceSelection(), path);
        }
    }

    private void HexViewport_OnInteractionRequested(object? sender, HexViewportInteractionEventArgs e)
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel)
        {
            return;
        }

        HexViewportInteractionIntent intent = e.Intent;
        switch (intent)
        {
            case { Trigger: HexViewportInteractionTrigger.Select, Address: long selected }:
                viewModel.SelectByte(selected);
                break;
            case { Trigger: HexViewportInteractionTrigger.Activate, Address: long activated }:
                BeginInlineHexByteEdit(viewModel, activated, intent.Bounds);
                break;
            case { Trigger: HexViewportInteractionTrigger.Context, Address: long address }:
                OpenByteContextMenu(viewModel, address);
                break;
            case { Trigger: HexViewportInteractionTrigger.StructuralContext }:
                OpenStructuralContextMenu(viewModel, intent.StructuralBlockIndex);
                break;
            case { Trigger: HexViewportInteractionTrigger.MoveSelection }:
                viewModel.MoveSelection(intent.Delta);
                break;
            case { Trigger: HexViewportInteractionTrigger.Scroll }:
                RequestDocumentScroll(viewModel, intent.Delta);
                break;
            default:
                break;
        }
    }

    private void OpenByteContextMenu(HexEditorWorkspaceViewModel viewModel, long address)
    {
        _contextAddress = address;
        _contextEdit.Header = viewModel.Text.HexEditorEditByteLabel;
        BindContextCommand(_contextInsertBefore, viewModel.Text.HexEditorContextInsertZeroBeforeLabel, viewModel.InsertZeroBeforeCommand, address);
        BindContextCommand(_contextInsertAfter, viewModel.Text.HexEditorContextInsertZeroAfterLabel, viewModel.InsertZeroAfterCommand, address);
        BindContextCommand(_contextInsertManyBefore, viewModel.Text.HexEditorContextInsertBytesBeforeLabel, viewModel.RequestInsertBytesBeforeCommand, address);
        BindContextCommand(_contextInsertManyAfter, viewModel.Text.HexEditorContextInsertBytesAfterLabel, viewModel.RequestInsertBytesAfterCommand, address);
        BindContextCommand(_contextDeleteByte, viewModel.Text.HexEditorContextDeleteByteLabel, viewModel.DeleteByteCommand, address);
        BindContextCommand(_contextSetToZero, viewModel.Text.HexEditorContextSetToZeroLabel, viewModel.SetByteToZeroCommand, address);
        BindContextCommand(_contextSetToFf, viewModel.Text.HexEditorContextSetToFfLabel, viewModel.SetByteToFfCommand, address);
        _hexByteContextMenu.Open(HexViewport);
    }

    private void OpenStructuralContextMenu(HexEditorWorkspaceViewModel viewModel, int blockIndex)
    {
        if (viewModel.GetChangedBlock(blockIndex) is not { } block)
        {
            return;
        }

        BindContextCommand(_structuralGoToStart, viewModel.Text.HexEditorContextGoToBlockStartLabel, viewModel.GoToChangedBlockStartCommand, block);
        BindContextCommand(_structuralGoToEnd, viewModel.Text.HexEditorContextGoToBlockEndLabel, viewModel.GoToChangedBlockEndCommand, block);
        _structuralBlockContextMenu.Open(HexViewport);
    }

    private void HexByteEditBox_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape && DataContext is HexEditorWorkspaceViewModel { IsInlineEditActive: true } viewModel)
        {
            _ = CompleteInlineEdit(viewModel, commit: e.Key == Key.Enter);
            e.Handled = true;
        }
    }

    private void HexByteEditBox_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is HexEditorWorkspaceViewModel viewModel)
        {
            _ = CompleteInlineEdit(viewModel, commit: true);
        }
    }

    private void HexTextInput_OnGotFocus(object? sender, FocusChangedEventArgs _)
    {
        if (DataContext is HexEditorWorkspaceViewModel viewModel)
        {
            viewModel.SetTextEntryFocused(true);
        }
    }

    private void HexTextInput_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is HexEditorWorkspaceViewModel viewModel)
        {
            viewModel.SetTextEntryFocused(false);
        }
    }

    private void AsciiSearch_OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (e.Text?.Any(character => !IsPrintableAscii(character)) == true)
        {
            e.Handled = true;
        }
    }

    private static bool IsPrintableAscii(char value)
    {
        return value is >= (char)0x20 and <= (char)0x7E;
    }

    private static void AsciiSearch_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox { Text: { } text } textBox)
        {
            return;
        }

        string filtered = new([.. text.Where(IsPrintableAscii)]);
        if (string.Equals(text, filtered, StringComparison.Ordinal))
        {
            return;
        }

        int selectionStart = Math.Min(textBox.SelectionStart, filtered.Length);
        textBox.Text = filtered;
        textBox.SelectionStart = selectionStart;
    }

    private void ContextEdit_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is HexEditorWorkspaceViewModel viewModel &&
            _contextAddress is long address &&
            HexViewport.TryGetCellBounds(address, out Rect bounds))
        {
            BeginInlineHexByteEdit(viewModel, address, bounds);
        }
    }

    private void BeginInlineHexByteEdit(
        HexEditorWorkspaceViewModel viewModel,
        long address,
        Rect bounds)
    {
        _ = CompleteInlineEdit(viewModel, commit: true);
        viewModel.BeginByteEditCommand.Execute(address);
        if (!viewModel.IsInlineEditActive)
        {
            return;
        }

        HexInlineEditor.Text = viewModel.GetCurrentHex(address);
        HexInlineEditor.Width = Math.Max(24, bounds.Width - 2);
        HexInlineEditor.Height = bounds.Height;
        HexInlineEditor.Margin = new Thickness(bounds.X + 1, bounds.Y, 0, 0);
        FocusAndSelectAll(HexInlineEditor);
    }

    // False: the value was rejected, so the editor stays open over its byte.
    private bool CompleteInlineEdit(HexEditorWorkspaceViewModel viewModel, bool commit)
    {
        if (viewModel.ActiveInlineEditAddress is not long address)
        {
            return true;
        }

        if (commit)
        {
            viewModel.CommitByteEditCommand.Execute(new HexEditorByteEditRequest(address, HexInlineEditor.Text ?? string.Empty));
            if (viewModel.IsInlineEditActive)
            {
                viewModel.SetTextEntryFocused(true);
                FocusAndSelectAll(HexInlineEditor);
                return false;
            }
        }
        else
        {
            viewModel.CancelByteEditCommand.Execute(address);
        }

        viewModel.SetTextEntryFocused(false);
        _ = HexViewport.Focus();
        return true;
    }

    private static void BindContextCommand(MenuItem menuItem, string header, ICommand command, object parameter)
    {
        menuItem.Header = header;
        menuItem.Command = command;
        menuItem.CommandParameter = parameter;
    }

    private void HexDocumentScrollBar_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel)
        {
            return;
        }

        int row = checked((int)Math.Floor(e.NewValue));
        if (row == viewModel.ViewportStartRow && !_isDocumentScrollQueued)
        {
            return;
        }
        if (!CompleteInlineEdit(viewModel, commit: true))
        {
            (sender as ScrollBar)?.SetCurrentValue(RangeBase.ValueProperty, viewModel.ViewportStartRow);
            return;
        }
        _pendingDocumentScrollRow = row;
        QueueDocumentScroll(viewModel);
    }

    private void HexDocumentSurface_OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel || e.Delta.Y == 0)
        {
            return;
        }

        const int rowsPerWheelStep = 3;
        RequestDocumentScroll(viewModel, e.Delta.Y < 0 ? rowsPerWheelStep : -rowsPerWheelStep);
        e.Handled = true;
    }

    private void HexDocumentSurface_OnPointerMoved(object? sender, PointerEventArgs e)
    {
        HexViewport.UpdateHoveredCell(e.GetPosition(HexViewport));
    }

    private void HexDocumentSurface_OnPointerExited(object? sender, PointerEventArgs e)
    {
        HexViewport.ClearHoveredCell();
    }

    private void HexDocumentSurface_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel)
        {
            return;
        }

        Point point = e.GetPosition(HexViewport);
        bool isRightButton = e.GetCurrentPoint(HexDocumentSurface).Properties.IsRightButtonPressed;
        if (isRightButton && HexViewport.TryGetStructuralBlockAt(point, out HexViewportCell structuralCell, out _))
        {
            _ = HexViewport.Focus();
            OpenStructuralContextMenu(viewModel, structuralCell.StructuralBlockIndex);
            e.Handled = true;
            return;
        }

        if (!HexViewport.TryGetCellAt(point, out HexViewportCell cell, out _) &&
            !HexViewport.TryGetAsciiCellAt(point, out cell, out _))
        {
            return;
        }

        _ = HexViewport.Focus();
        viewModel.SelectByte(cell.Address);
        if (isRightButton)
        {
            OpenByteContextMenu(viewModel, cell.Address);
        }

        e.Handled = true;
    }

    private void HexDocumentSurface_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is HexEditorWorkspaceViewModel viewModel &&
            HexViewport.TryGetCellAt(e.GetPosition(HexViewport), out HexViewportCell cell, out Rect bounds))
        {
            BeginInlineHexByteEdit(viewModel, cell.Address, bounds);
            e.Handled = true;
        }
    }

    private void RequestDocumentScroll(HexEditorWorkspaceViewModel viewModel, int rowDelta)
    {
        if (!CompleteInlineEdit(viewModel, commit: true))
        {
            return;
        }
        int currentTarget = _isDocumentScrollQueued
            ? _pendingDocumentScrollRow
            : viewModel.ViewportStartRow;
        _pendingDocumentScrollRow = Math.Clamp(
            currentTarget + rowDelta,
            0,
            viewModel.DocumentScrollMaximum);
        QueueDocumentScroll(viewModel);
    }

    private void QueueDocumentScroll(HexEditorWorkspaceViewModel viewModel)
    {
        if (_isDocumentScrollQueued)
        {
            return;
        }

        _isDocumentScrollQueued = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                _isDocumentScrollQueued = false;
                viewModel.SetViewportStartRowCommand.Execute(_pendingDocumentScrollRow);
            },
            DispatcherPriority.Render);
    }

}
