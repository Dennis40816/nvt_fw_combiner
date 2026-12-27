using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Hosts separate run-report and refreshable System Information views.</summary>
public sealed partial class MessageCenterModal : UserControl
{
    /// <summary>Routes the import request to the window's sole bounded file loader.</summary>
    public event EventHandler<RoutedEventArgs>? LoadReportRequested;

    private void LoadReportButton_OnClick(object? sender, RoutedEventArgs e)
    {
        LoadReportRequested?.Invoke(sender, e);
    }

    // Every release counts, as on a button. Tapped is not raised for the second click of a quick pair.
    private void DebugActivitySwitchText_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left && sender is Control text &&
            new Rect(text.Bounds.Size).Contains(e.GetPosition(text)))
        {
            (DataContext as MessageCenterViewModel)?.ToggleDebugActivityCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        bool compact = availableSize.Width < 1200;
        MessageCenterSurface.Margin = compact ? new Thickness(14, 10, 14, 12) : new Thickness(24, 16);
        MessageCenterBody.ColumnDefinitions[0].Width = new GridLength(compact ? 200 : 296);
        // The wide reference measures its insets from a 1 px outline. The shared modal keeps its 2 px frame.
        MessageCenterNavigationRail.Padding = compact ? new Thickness(8, 20) : new Thickness(11, 19, 12, 20);
        MessageCenterContent.Margin = compact ? new Thickness(24, 24, 24, 20) : new Thickness(31, 23);
        return base.MeasureOverride(availableSize);
    }

    /// <summary>Initializes the generated view.</summary>
    public MessageCenterModal()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => FocusCloseButton();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible && VisualRoot is not null)
            {
                FocusCloseButton();
            }
        };
    }

    private void FocusCloseButton()
    {
        Dispatcher.UIThread.Post(() => _ = CloseButton.Focus(), DispatcherPriority.Input);
    }

    private void MessageCenterModal_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is MessageCenterViewModel viewModel)
        {
            viewModel.CloseCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void ExportDiagnosticsButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, ExportDiagnosticsAsync);
    }

    private async Task ExportDiagnosticsAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storageProvider)
        {
            return;
        }

        await ExportWithPickerAsync(async text =>
        {
            using IStorageFile? file = await FirmwareFilePickerDialogs.PickDiagnosticsSaveFileAsync(
                storageProvider,
                "nvt-fw-combiner-diagnostics.json",
                text);
            return file is null ? null : file.TryGetLocalPath() ??
                throw new IOException("Diagnostics export requires a local destination.");
        });
    }

    internal async Task ExportWithPickerAsync(Func<ShellTextResources, Task<string?>> pickPathAsync)
    {
        ArgumentNullException.ThrowIfNull(pickPathAsync);
        if (DataContext is not MessageCenterViewModel viewModel || !viewModel.IsOpen)
        {
            return;
        }

        long contextGeneration = viewModel.ExportContextGeneration;
        string? path;
        try
        {
            path = await pickPathAsync(viewModel.Text);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            if (ReferenceEquals(DataContext, viewModel) && viewModel.IsExportContextCurrent(contextGeneration))
            {
                viewModel.ReportExportFailure();
            }
            return;
        }
        if (!string.IsNullOrWhiteSpace(path) &&
            ReferenceEquals(DataContext, viewModel) &&
            viewModel.IsExportContextCurrent(contextGeneration))
        {
            await viewModel.ExportAsync(path, CancellationToken.None);
        }
    }
}
