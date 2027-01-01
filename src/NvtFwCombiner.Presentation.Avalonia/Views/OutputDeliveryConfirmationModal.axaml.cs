using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Shared accessible pre-delivery confirmation for all composition Builds.</summary>
public sealed partial class OutputDeliveryConfirmationModal : UserControl
{
    /// <summary>Retained open state used for focus entry and safe focus restoration.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<OutputDeliveryConfirmationModal, bool>(nameof(IsOpen));

    private IInputElement? _returnFocus;
    private NavigationMethod _returnMethod;
    private Func<bool>? _canRestoreFocus;
    private int _confirmationInProgress;
    private bool _isFocusRestorePending;

    /// <summary>Initializes the generated accessible confirmation view.</summary>
    public OutputDeliveryConfirmationModal()
    {
        InitializeComponent();
        AttachedToVisualTree += OnAttachedToVisualTree;
        PropertyChanged += OutputDeliveryConfirmationModal_OnPropertyChanged;
    }

    /// <summary>Gets or sets whether the retained Build Settings surface is active.</summary>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (IsOpen)
        {
            EnterModal();
        }
    }

    private void OutputDeliveryConfirmationModal_OnPropertyChanged(
        object? sender,
        AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsOpenProperty || VisualRoot is null)
        {
            return;
        }

        if (IsOpen)
        {
            EnterModal();
        }
        else
        {
            foreach (ComboBox combo in VendorSection.GetVisualDescendants().OfType<ComboBox>().ToArray())
            {
                combo.IsDropDownOpen = false;
            }
            _isFocusRestorePending = true;
            Dispatcher.UIThread.Post(RestoreFocusAfterClose, DispatcherPriority.Input);
        }
    }

    internal void CaptureReturnFocus(IInputElement returnFocus, NavigationMethod returnMethod, Func<bool>? canRestoreFocus = null)
    {
        _returnFocus = returnFocus ?? throw new ArgumentNullException(nameof(returnFocus));
        _returnMethod = returnMethod;
        _canRestoreFocus = canRestoreFocus;
        _isFocusRestorePending = false;
    }

    internal bool TryBeginConfirmation()
    {
        return Interlocked.CompareExchange(ref _confirmationInProgress, 1, 0) == 0;
    }

    internal void EndConfirmation()
    {
        _ = Interlocked.Exchange(ref _confirmationInProgress, 0);
        RetryPendingFocusRestore();
    }

    internal void RetryPendingFocusRestore()
    {
        if (!IsOpen && _isFocusRestorePending)
        {
            Dispatcher.UIThread.Post(RestoreFocusAfterClose, DispatcherPriority.Input);
        }
    }

    private void EnterModal()
    {
        if (_returnFocus is null)
        {
            _returnFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            _returnMethod = ModalInitialFocus.ReturnMethod(_returnFocus);
        }
        BuildSettingsViewport.Offset = default;
        Dispatcher.UIThread.Post(
            () => _ = CancelButton.Focus(),
            DispatcherPriority.Input);
    }

    private void RestoreFocusAfterClose()
    {
        if (!_isFocusRestorePending ||
            Volatile.Read(ref _confirmationInProgress) != 0 ||
            _canRestoreFocus?.Invoke() == false)
        {
            return;
        }

        if (_returnFocus?.Focus(_returnMethod) == true)
        {
            _isFocusRestorePending = false;
            _returnFocus = null;
            _canRestoreFocus = null;
        }
    }

    private void RunToggle_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox toggle)
        {
            OutputLayoutVisuals.Resource(toggle, CheckBox.ForegroundProperty,
                toggle.IsChecked is null ? "NfcWarningTextBrush" :
                toggle.IsChecked == true ? "NfcTextBrush" : "NfcTextMutedBrush");
        }
    }

    private OutputDeliveryConfirmationViewModel? Model => DataContext as OutputDeliveryConfirmationViewModel;

    private void BundleToggle_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        Model?.SetBundleEnabled(BundleToggle.IsChecked == true);
    }

    private void AdditionalToggle_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        Model?.SetAdditionalDeliveryEnabled(AdditionalToggle.IsChecked == true);
    }

    private void SourcesDisclosureToggle_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        Model?.SetSourcesExpanded(SourcesDisclosureToggle.IsChecked == true);
    }

    private void FolderNameInput_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        Model?.SetBundleFolderName(FolderNameInput.Text ?? string.Empty);
    }

    private void OutputFileNameInput_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        Model?.SetOutputFileName(OutputFileNameInput.Text ?? string.Empty);
    }

    private void AdditionalOutputFileNameInput_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        Model?.SetAdditionalOutputFileName(AdditionalOutputFileNameInput.Text ?? string.Empty);
    }

    private void BeginNameEdit(
        TextBox input,
        Action<OutputDeliveryConfirmationViewModel> begin,
        Func<OutputDeliveryConfirmationViewModel, bool> isEditing)
    {
        if (Model is not { } viewModel) { return; }
        begin(viewModel);
        FocusNameInput(input, () => isEditing(viewModel));
    }

    private void EndNameEdit(Button edit, Action<OutputDeliveryConfirmationViewModel> complete)
    {
        if (Model is not { } viewModel) { return; }
        complete(viewModel);
        FocusEditButton(edit);
    }

    private void EditOutputFileNameButton_OnClick(object? sender, RoutedEventArgs e)
    {
        BeginNameEdit(OutputFileNameInput, static model => model.BeginOutputFileNameEdit(),
            static model => model.IsOutputFileNameEditing);
    }

    private void EditAdditionalOutputFileNameButton_OnClick(object? sender, RoutedEventArgs e)
    {
        BeginNameEdit(AdditionalOutputFileNameInput, static model => model.BeginAdditionalOutputFileNameEdit(),
            static model => model.IsAdditionalOutputFileNameEditing);
    }

    private void EditBundleDestinationButton_OnClick(object? sender, RoutedEventArgs e)
    {
        BeginNameEdit(FolderNameInput, static model => model.BeginBundleDestinationEdit(),
            static model => model.IsBundleDestinationEditing);
    }

    private void CompleteOutputFileNameEditButton_OnClick(object? sender, RoutedEventArgs e)
    {
        EndNameEdit(EditOutputFileNameButton, static model => model.CompleteOutputFileNameEdit());
    }

    private void CompleteAdditionalOutputFileNameEditButton_OnClick(object? sender, RoutedEventArgs e)
    {
        EndNameEdit(
            EditAdditionalOutputFileNameButton,
            static model => model.CompleteAdditionalOutputFileNameEdit());
    }

    private void CompleteBundleDestinationEditButton_OnClick(object? sender, RoutedEventArgs e)
    {
        EndNameEdit(EditBundleDestinationButton, static model => model.CompleteBundleDestinationEdit());
    }

    private void OutputFileNameInput_OnKeyDown(object? sender, KeyEventArgs e)
    {
        CompleteNameEditOnEnter(sender, e, CompleteOutputFileNameEditButton_OnClick);
    }

    private void AdditionalOutputFileNameInput_OnKeyDown(object? sender, KeyEventArgs e)
    {
        CompleteNameEditOnEnter(sender, e, CompleteAdditionalOutputFileNameEditButton_OnClick);
    }

    private void FolderNameInput_OnKeyDown(object? sender, KeyEventArgs e)
    {
        CompleteNameEditOnEnter(sender, e, CompleteBundleDestinationEditButton_OnClick);
    }

    private void EditFillByteButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not OutputDeliveryConfirmationViewModel { FillByteOptions: { } fill }) { return; }
        fill.BeginEdit();
        FocusNameInput(FillByteInput, () => fill.IsEditing);
    }

    private void CompleteFillByteEditButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not OutputDeliveryConfirmationViewModel { FillByteOptions: { } fill }) { return; }
        fill.CompleteEdit();
        if (!fill.IsEditing) { FocusEditButton(EditFillByteButton); }
    }

    private void FillByteInput_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not OutputDeliveryConfirmationViewModel { FillByteOptions: { } fill }) { return; }
        if (e.Key == Key.Enter)
        {
            CompleteFillByteEditButton_OnClick(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // Esc only closes the box. It must not reach the dialog, which would cancel the whole build.
            fill.CancelEdit();
            FocusEditButton(EditFillByteButton);
            e.Handled = true;
        }
    }

    private static void FocusNameInput(TextBox input, Func<bool> isEditing)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (isEditing())
                {
                    _ = input.Focus(NavigationMethod.Tab);
                    input.SelectAll();
                }
            },
            DispatcherPriority.Input);
    }

    private static void FocusEditButton(Button button)
    {
        Dispatcher.UIThread.Post(() => _ = button.Focus(NavigationMethod.Tab), DispatcherPriority.Input);
    }

    private static void CompleteNameEditOnEnter(object? sender, KeyEventArgs e, EventHandler<RoutedEventArgs> completeEdit)
    {
        if (e.Key != Key.Enter) { return; }
        completeEdit(sender, e);
        e.Handled = true;
    }

    private void ChooseParentButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, ChooseParentFromPickerAsync);
    }

    private async Task ChooseParentFromPickerAsync()
    {
        if (DataContext is not OutputDeliveryConfirmationViewModel viewModel ||
            TopLevel.GetTopLevel(this) is not { StorageProvider: { } storageProvider })
        {
            return;
        }

        await ChooseParentWithPickerAsync(viewModel, () => FirmwareFilePickerDialogs.PickBundleParentDirectoryAsync(
            storageProvider,
            viewModel.Text.OutputDeliveryChooseParentLabel));
    }

    internal static async Task ChooseParentWithPickerAsync(
        OutputDeliveryConfirmationViewModel viewModel,
        Func<Task<string?>> pickDirectoryAsync)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(pickDirectoryAsync);
        if (!viewModel.IsOpen) { return; }
        long generation = viewModel.PreparationGeneration;
        string? directory = await pickDirectoryAsync();
        if (directory is not null && viewModel.IsPreparationCurrent(generation))
        {
            viewModel.SetParentDirectory(directory);
        }
    }

    private void ConfirmButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, ConfirmClickedAsync);
    }

    private async Task ConfirmClickedAsync()
    {
        if (DataContext is not OutputDeliveryConfirmationViewModel viewModel)
        {
            return;
        }

        // The original Build is awaiting this decision, so do not enter another Build or picker.
        if (viewModel.IsScriptLengthConfirmation)
        {
            viewModel.ConfirmScriptOutputLength();
            return;
        }

        if (!TryBeginConfirmation())
        {
            return;
        }

        ConfirmButton.IsEnabled = false;
        try
        {
            await ConfirmOnceAsync(viewModel);
        }
        finally
        {
            ConfirmButton.IsEnabled = viewModel.CanConfirm;
            EndConfirmation();
        }
    }

    private async Task ConfirmOnceAsync(OutputDeliveryConfirmationViewModel viewModel)
    {

        if (viewModel.BundleEnabled)
        {
            await viewModel.ConfirmBundleAsync();
            return;
        }

        if (!await viewModel.PrepareModeSpecificAsync())
        {
            return;
        }

        if (TopLevel.GetTopLevel(this) is not { StorageProvider: { } storageProvider })
        {
            return;
        }

        await ConfirmPreparedLooseWithPickersAsync(
            viewModel,
            () => viewModel.IsReplaceOutput
                ? FirmwareFilePickerDialogs.PickReplacedFirmwareOutputPathAsync(
                    storageProvider,
                    viewModel.DeliveryOutputFileName, viewModel.VendorOptions.ResolveOutputFileName)
                : FirmwareFilePickerDialogs.PickMergedFirmwareOutputPathAsync(
                    storageProvider,
                    viewModel.DeliveryOutputFileName, viewModel.VendorOptions.ResolveOutputFileName),
            () => FirmwareFilePickerDialogs.PickAbAFlashCodeOutputPathAsync(
                storageProvider,
                viewModel.DeliveryAdditionalOutputFileName, viewModel.VendorOptions.ResolveOutputFileName));
    }

    internal static async Task ConfirmPreparedLooseWithPickersAsync(
        OutputDeliveryConfirmationViewModel viewModel,
        Func<Task<string?>> pickPrimaryAsync,
        Func<Task<string?>> pickAdditionalAsync)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(pickPrimaryAsync);
        ArgumentNullException.ThrowIfNull(pickAdditionalAsync);

        if (!viewModel.IsOpen || !viewModel.CanConfirm) { return; }
        long generation = viewModel.PreparationGeneration;

        string? outputPath = await pickPrimaryAsync();
        if (outputPath is null || !viewModel.IsPreparationCurrent(generation) || viewModel.RefusesPickedName(outputPath))
        {
            return;
        }

        string? additionalPath = null;
        if (viewModel.AdditionalDeliveryEnabled && !viewModel.BundleEnabled)
        {
            additionalPath = await pickAdditionalAsync();
            if (additionalPath is null || !viewModel.IsPreparationCurrent(generation))
            {
                return;
            }
        }

        bool primaryAutomatic =
            viewModel.OutputFileNameUsesAutomaticName &&
            StringComparer.Ordinal.Equals(Path.GetFileName(outputPath), viewModel.DeliveryOutputFileName);
        bool additionalAutomatic = additionalPath is not null && viewModel.AdditionalOutputFileNameUsesAutomaticName &&
            StringComparer.Ordinal.Equals(
                Path.GetFileName(additionalPath),
                viewModel.DeliveryAdditionalOutputFileName);
        await viewModel.ConfirmLooseAsync(
            new RunDestination.Loose(
                OutputTarget.FromPath(outputPath, primaryAutomatic),
                additionalPath is null ? null : OutputTarget.FromPath(additionalPath, additionalAutomatic)),
            prepareModeSpecific: false);
    }

    private void OutputDeliveryConfirmationModal_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is OutputDeliveryConfirmationViewModel viewModel)
        {
            viewModel.CancelCommand.Execute(null);
            e.Handled = true;
        }
    }
}
