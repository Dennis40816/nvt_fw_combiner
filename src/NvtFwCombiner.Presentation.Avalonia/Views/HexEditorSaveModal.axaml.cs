using Avalonia.Controls;
using Avalonia.Interactivity;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Confirmation surface for exporting staged Hex Editor bytes as a generated BIN.</summary>
public sealed partial class HexEditorSaveModal : UserControl
{
    /// <summary>Initializes the generated Avalonia view.</summary>
    public HexEditorSaveModal()
    {
        InitializeComponent();
        ModalInitialFocus.Register(this, () => CloseButton);
    }

    private void ConfirmHexEditorSaveButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, ConfirmSaveFromPickerAsync);
    }

    private async Task ConfirmSaveFromPickerAsync()
    {
        if (DataContext is not HexEditorWorkspaceViewModel viewModel ||
            TopLevel.GetTopLevel(this) is not { StorageProvider: { } storageProvider })
        {
            return;
        }

        await ConfirmSaveWithPickerAsync(() => FirmwareFilePickerDialogs.PickEditedFirmwareOutputPathAsync(
            storageProvider,
            viewModel.SuggestedOutputFileName));
    }

    internal async Task ConfirmSaveWithPickerAsync(Func<Task<string?>> pickOutputAsync)
    {
        ArgumentNullException.ThrowIfNull(pickOutputAsync);
        if (DataContext is not HexEditorWorkspaceViewModel viewModel || !viewModel.CanSave)
        {
            return;
        }

        (long Dialog, long Document) context = viewModel.CaptureSaveContext();
        string? outputPath = await pickOutputAsync();
        if (string.IsNullOrWhiteSpace(outputPath) ||
            !ReferenceEquals(DataContext, viewModel) ||
            !viewModel.IsSaveContextCurrent(context))
        {
            return;
        }

        viewModel.IsSaveConfirmationOpen = false;
        await viewModel.SaveAsAsync(outputPath);
    }
}
