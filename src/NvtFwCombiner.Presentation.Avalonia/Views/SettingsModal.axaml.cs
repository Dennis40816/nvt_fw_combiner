using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Application-level preferences and support surface that preserves workflow page state.</summary>
public sealed partial class SettingsModal : UserControl
{
    /// <summary>Canonical application-modal open state owned by the shell ViewModel.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<SettingsModal, bool>(nameof(IsOpen));

    /// <summary>Each version table grid needs its own collection of the same column definitions.</summary>
    public static ColumnDefinitions VersionTableColumns => new("1.1*,1.4*,1*,Auto,32,32");

    private IInputElement? _returnFocus;
    private NavigationMethod _returnMethod;
    private TopLevel? _owningTopLevel;
    private SettingsViewModel? _settings;
    private IInputElement? _confirmationReturnFocus;
    private NavigationMethod _confirmationReturnMethod;
    private readonly HashSet<EventBufferFormatDraftRowViewModel> _observedFormatRows = [];

    /// <summary>Initializes the generated view.</summary>
    public SettingsModal()
    {
        InitializeComponent();
        AttachedToVisualTree += SettingsModal_OnAttachedToVisualTree;
        DetachedFromVisualTree += SettingsModal_OnDetachedFromVisualTree;
        PropertyChanged += SettingsModal_OnPropertyChanged;
        DataContextChanged += (_, _) => ObserveSettings(VisualRoot is null ? null : DataContext as MainWindowViewModel);
    }

    /// <summary>Gets or sets whether the retained modal content is currently active.</summary>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    internal int ObservedEventBufferFormatRowCount => _observedFormatRows.Count;

    private void SettingsModal_OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _owningTopLevel = TopLevel.GetTopLevel(this);
        ObserveSettings(DataContext as MainWindowViewModel);
        // Recover before default Tab navigation when removal leaves no modal descendant focused.
        _owningTopLevel?.AddHandler(KeyDownEvent, SettingsModal_OnTabKeyDown, RoutingStrategies.Tunnel);
        // A removed chip can leave no focused descendant to bubble Escape through this modal.
        _owningTopLevel?.AddHandler(KeyDownEvent, SettingsModal_OnKeyDown, RoutingStrategies.Bubble);
        if (IsOpen)
        {
            EnterModal();
        }
    }

    private void SettingsModal_OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _owningTopLevel?.RemoveHandler(KeyDownEvent, SettingsModal_OnTabKeyDown);
        _owningTopLevel?.RemoveHandler(KeyDownEvent, SettingsModal_OnKeyDown);
        _owningTopLevel = null;
        _settings?.InvalidateUpdateSourceBrowse();
        ObserveSettings(null);
        _confirmationReturnFocus = null;
    }

    private void ObserveSettings(MainWindowViewModel? viewModel)
    {
        if (_settings is not null)
        {
            _settings.PropertyChanged -= Settings_OnPropertyChanged;
            _settings.VersionConfirmationRequested -= Settings_VersionConfirmationRequested;
            _settings.ToolchainBrowseRequested -= Settings_ToolchainBrowseRequested;
            _settings.EventBufferFormatRows.CollectionChanged -= FormatRows_OnCollectionChanged;
        }
        _settings = viewModel?.Settings;
        if (_settings is not null)
        {
            _settings.PropertyChanged += Settings_OnPropertyChanged;
            _settings.VersionConfirmationRequested += Settings_VersionConfirmationRequested;
            _settings.ToolchainBrowseRequested += Settings_ToolchainBrowseRequested;
            _settings.EventBufferFormatRows.CollectionChanged += FormatRows_OnCollectionChanged;
        }
        ResetObservedRows();
    }

    private void ResetObservedRows()
    {
        foreach (EventBufferFormatDraftRowViewModel row in _observedFormatRows)
        {
            row.PropertyChanged -= FormatRow_OnPropertyChanged;
        }
        _observedFormatRows.Clear();
        if (_settings is null) { return; }
        foreach (EventBufferFormatDraftRowViewModel row in _settings.EventBufferFormatRows)
        {
            ObserveFormatRow(row);
        }
    }

    private void FormatRows_OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            ResetObservedRows();
            return;
        }
        if (e.OldItems is not null)
        {
            foreach (EventBufferFormatDraftRowViewModel row in e.OldItems)
            {
                row.PropertyChanged -= FormatRow_OnPropertyChanged;
                _ = _observedFormatRows.Remove(row);
            }
        }
        if (e.NewItems is not null)
        {
            foreach (EventBufferFormatDraftRowViewModel row in e.NewItems) { ObserveFormatRow(row); }
        }
    }

    private void ObserveFormatRow(EventBufferFormatDraftRowViewModel row)
    {
        if (_observedFormatRows.Add(row)) { row.PropertyChanged += FormatRow_OnPropertyChanged; }
    }

    private void FormatRow_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EventBufferFormatDraftRowViewModel.IsAddingRecognitionValue) ||
            sender is not EventBufferFormatDraftRowViewModel row)
        {
            return;
        }

        bool adding = row.IsAddingRecognitionValue;
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsOpen || row.IsAddingRecognitionValue != adding)
            {
                return;
            }

            Control? target = adding
                ? this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(control =>
                    ReferenceEquals(control.DataContext, row) &&
                    control.IsEffectivelyVisible &&
                    control.GetValue(AutomationProperties.NameProperty) == row.RecognitionValueLabel)
                : this.GetVisualDescendants().OfType<Button>().FirstOrDefault(control =>
                    ReferenceEquals(control.Command, row.BeginAddRecognitionValueCommand) && control.IsEffectivelyVisible);
            _ = target?.Focus(NavigationMethod.Tab);
        }, DispatcherPriority.Input);
    }

    private void Settings_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsOpen) { return; }
        if (e.PropertyName == nameof(SettingsViewModel.IsVersionSelected) ||
            (e.PropertyName == nameof(SettingsViewModel.HasPendingRecoveryNotice) && _settings!.HasPendingRecoveryNotice))
        {
            Dispatcher.UIThread.Post(() => FocusSettings(entering: false), DispatcherPriority.Input);
            return;
        }
        if (e.PropertyName is not (nameof(SettingsViewModel.IsEventBufferFormatCloseConfirmationOpen) or
            nameof(SettingsViewModel.IsToolchainCloseConfirmationOpen)))
        {
            return;
        }
        bool toolchain = _settings!.IsToolchainCloseConfirmationOpen ||
            e.PropertyName == nameof(SettingsViewModel.IsToolchainCloseConfirmationOpen);
        bool open = _settings.IsEventBufferFormatCloseConfirmationOpen || _settings.IsToolchainCloseConfirmationOpen;
        IInputElement? returnFocus = _confirmationReturnFocus;
        NavigationMethod returnMethod = _confirmationReturnMethod;
        _confirmationReturnFocus = open ? _owningTopLevel?.FocusManager?.GetFocusedElement() : null;
        _confirmationReturnMethod = ModalInitialFocus.ReturnMethod(_confirmationReturnFocus);
        SettingsHeader.IsEnabled = !open;
        Control[] descendants = [.. this.GetVisualDescendants().OfType<Control>()];
        Control? rail = descendants.FirstOrDefault(control => control.Name == "SettingsNavigationRail");
        _ = rail?.IsEnabled = !open;
        string pageName = toolchain ? "ToolchainPageRoot" : "EventBufferFormatPageRoot";
        string confirmationName = toolchain ? "ToolchainCloseConfirmation" : "EventBufferFormatCloseConfirmation";
        Grid? editor = descendants.OfType<Grid>().FirstOrDefault(control => control.Name == pageName);
        if (editor is not null)
        {
            foreach (Control child in editor.Children)
            {
                child.IsEnabled = !open || child.Name == confirmationName;
            }
        }
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsOpen || _settings is null ||
                (_settings.IsEventBufferFormatCloseConfirmationOpen || _settings.IsToolchainCloseConfirmationOpen) != open) { return; }
            if (open)
            {
                if (DataContext is MainWindowViewModel { CanRestoreSettingsFocus: false }) { return; }
                _ = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(
                    button => ReferenceEquals(button.Command, toolchain ? _settings.CancelToolchainCloseCommand : _settings.CancelEventBufferFormatCloseCommand))?.Focus();
            }
            else if (returnFocus is not Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } control ||
                !control.Focus(returnMethod))
            {
                _ = CloseButton.Focus(returnMethod);
            }
        }, DispatcherPriority.Input);
    }

    private void SettingsModal_OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsOpenProperty) { return; }
        if (!IsOpen) { _settings?.InvalidateUpdateSourceBrowse(); }
        if (VisualRoot is null) { return; }

        if (IsOpen)
        {
            EnterModal();
        }
        else
        {
            _settings?.InvalidateToolchainOperations();
            Dispatcher.UIThread.Post(RestoreFocusAfterClose, DispatcherPriority.Input);
        }
    }

    private void RestoreFocusAfterClose()
    {
        if (DataContext is MainWindowViewModel viewModel &&
            viewModel.CanRestoreSettingsFocus)
        {
            _ = _returnFocus?.Focus(_returnMethod);
        }
    }

    private void EnterModal()
    {
        _returnFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        _returnMethod = ModalInitialFocus.ReturnMethod(_returnFocus);
        Dispatcher.UIThread.Post(() => FocusSettings(entering: true), DispatcherPriority.Input);
    }

    private void Settings_VersionConfirmationRequested(bool isAutomatic)
    {
        if (!IsOpen || (isAutomatic && _owningTopLevel?.FocusManager?.GetFocusedElement() is TextBox)) { return; }
        Dispatcher.UIThread.Post(() => FocusSettings(entering: false, questionRequested: true), DispatcherPriority.Input);
    }

    private void FocusSettings(bool entering, bool questionRequested = false)
    {
        // A question in front of Settings, such as the exit question, keeps the focus.
        if (!IsOpen || DataContext is MainWindowViewModel { CanRestoreSettingsFocus: false }) { return; }
        if (_settings is { IsVersionSelected: true, IsVersionConfirmationOpen: true } settings &&
            (questionRequested || !settings.HasPendingRecoveryNotice))
        {
            UpdateLayout();
            Button? cancel = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(
                button => button.Command == settings.CancelVersionConfirmationCommand);
            cancel?.FindAncestorOfType<Border>()?.BringIntoView();
            _ = cancel?.Focus(NavigationMethod.Tab);
        }
        else if (!questionRequested)
        {
            if (entering) { _ = CloseButton.Focus(); }
            if (_settings is { IsVersionSelected: true, HasPendingRecoveryNotice: true })
            {
                UpdateLayout();
                this.GetVisualDescendants().OfType<Border>().FirstOrDefault(
                    border => border.Name == "PendingRecoveryNotice")?.BringIntoView();
            }
        }
    }

    private void SettingsModal_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsOpen || e.Key != Key.Escape || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        System.Windows.Input.ICommand command = viewModel switch
        {
            _ when _owningTopLevel?.FocusManager?.GetFocusedElement() is Control
            { DataContext: EventBufferFormatDraftRowViewModel { IsAddingRecognitionValue: true } row } =>
                row.CancelAddRecognitionValueCommand,
            { Settings.IsEventBufferFormatCloseConfirmationOpen: true } => viewModel.Settings.CancelEventBufferFormatCloseCommand,
            { Settings.IsToolchainCloseConfirmationOpen: true } => viewModel.Settings.CancelToolchainCloseCommand,
            _ => viewModel.CloseSettingsCommand,
        };
        command.Execute(null);
        e.Handled = true;
    }

    private void SettingsModal_OnTabKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsOpen || e.Key != Key.Tab || (e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None ||
            DataContext is MainWindowViewModel { CanRestoreSettingsFocus: false })
        {
            return;
        }

        if (_owningTopLevel?.FocusManager?.GetFocusedElement() is Control
            { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } focused && this.IsVisualAncestorOf(focused))
        {
            return;
        }

        IEnumerable<Control> controls = this.GetVisualDescendants().OfType<Control>().Where(control =>
            control.Focusable && KeyboardNavigation.GetIsTabStop(control) &&
            control.IsEffectivelyVisible && control.IsEffectivelyEnabled);
        Control? target = e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            ? controls.LastOrDefault()
            : controls.FirstOrDefault();
        _ = target?.Focus(NavigationMethod.Tab, e.KeyModifiers);
        e.Handled = true;
    }

    private void Settings_ToolchainBrowseRequested(object? sender, EventArgs e)
    {
        UiEvents.Run(this, BrowseToolchainAsync);
    }

    private async Task BrowseToolchainAsync()
    {
        SettingsViewModel? settings = _settings;
        if (!IsOpen || settings is null || !settings.CanEditToolchain || _owningTopLevel is null) { return; }
        long operation = settings.ToolchainOperationGeneration;
        bool IsCurrent()
        {
            return IsOpen && ReferenceEquals(settings, _settings) && operation == settings.ToolchainOperationGeneration;
        }

        IReadOnlyList<IStorageFile> files = [];
        try
        {
            files = await _owningTopLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = (DataContext as MainWindowViewModel)!.Text.ToolchainBrowseLabel,
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Runtime DLL") { Patterns = ["*.dll"] }],
            });
            if (IsCurrent() &&
                files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                await settings.InspectToolchainPathAsync(path);
            }
        }
        catch (Exception)
        {
            if (IsCurrent())
            {
                settings.ReportToolchainBrowseFailure();
            }
        }
        finally { foreach (IStorageFile file in files) { file.Dispose(); } }
    }
}
