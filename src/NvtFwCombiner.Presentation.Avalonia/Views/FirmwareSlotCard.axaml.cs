using System.Globalization;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Reusable firmware input slot card with browse and drag/drop file selection.</summary>
public sealed partial class FirmwareSlotCard : UserControl
{
    // Owner 2026-12-09: at most three facts per row; narrower cards wrap to two, then one.
    private const double ThreeColumnMinimumWidth = 600;

    /// <summary>Formats the shared visible, assistive, and picker-title Browse phrase.</summary>
    public const string BrowseActionFormat = "{0} — {1}";
    private static readonly CompositeFormat BrowseActionCompositeFormat = CompositeFormat.Parse(BrowseActionFormat);

    /// <summary>Formats the shared visible and assistive Clear phrase.</summary>
    public const string ClearActionFormat = "{0} — {1}";

    internal Func<global::Avalonia.Platform.Storage.IStorageProvider, string, Task<string?>> PickFirmwareFileAsync { get; init; } =
        FirmwareFilePickerDialogs.PickFirmwareBinOpenFileAsync;

    /// <summary>Defines the localized browse button label.</summary>
    public static readonly StyledProperty<string> BrowseLabelProperty = AvaloniaProperty.Register<FirmwareSlotCard, string>(nameof(BrowseLabel), string.Empty);

    /// <summary>Gets or sets the localized browse button label.</summary>
    public string BrowseLabel
    {
        get => GetValue(BrowseLabelProperty);
        set => SetValue(BrowseLabelProperty, value);
    }

    /// <summary>Defines the localized selected-file clear label.</summary>
    public static readonly StyledProperty<string> ClearSelectionLabelProperty =
        AvaloniaProperty.Register<FirmwareSlotCard, string>(nameof(ClearSelectionLabel), string.Empty);

    /// <summary>Gets or sets the localized selected-file clear label.</summary>
    public string ClearSelectionLabel
    {
        get => GetValue(ClearSelectionLabelProperty);
        set => SetValue(ClearSelectionLabelProperty, value);
    }

    /// <summary>Defines the shared selected-file clear command.</summary>
    public static readonly StyledProperty<ICommand?> ClearSelectionCommandProperty =
        AvaloniaProperty.Register<FirmwareSlotCard, ICommand?>(nameof(ClearSelectionCommand));

    /// <summary>Defines the responsive number of columns used by compact firmware facts.</summary>
    public static readonly StyledProperty<int> FactColumnCountProperty =
        AvaloniaProperty.Register<FirmwareSlotCard, int>(nameof(FactColumnCount), 3);

    /// <summary>Gets or sets the shared selected-file clear command.</summary>
    public ICommand? ClearSelectionCommand
    {
        get => GetValue(ClearSelectionCommandProperty);
        set => SetValue(ClearSelectionCommandProperty, value);
    }

    /// <summary>Gets the current responsive firmware-fact column count.</summary>
    public int FactColumnCount => GetValue(FactColumnCountProperty);

    /// <summary>Initializes the firmware slot card.</summary>
    public FirmwareSlotCard()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, (_, _) => SelectLayoutInput());
        AddHandler(GotFocusEvent, (_, _) => SelectLayoutInput());
    }

    private void SelectLayoutInput()
    {
        if (!Display.HasFile || Display.SelectionId is not { } slot) { return; }
        TopLevel.GetTopLevel(this)?.GetVisualDescendants().OfType<OutputLayoutPanel>()
            .FirstOrDefault(panel => panel.IsEffectivelyVisible)?.SelectInput(slot);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        ApplyResponsiveLayout(availableSize.Width);
        return base.MeasureOverride(availableSize);
    }

    private void ApplyResponsiveLayout(double width)
    {
        int columns = width is > 0 and < 480 ? 1
            : width is > 0 and < ThreeColumnMinimumWidth ? 2 : 3;
        if (FactColumnCount == columns)
        {
            return;
        }

        SetCurrentValue(FactColumnCountProperty, columns);
    }

    private MainWindowViewModel? ShellViewModel =>
        ShellViewModelLocator.Find(this);

    internal static string FormatBrowseActionLabel(string browseLabel, string slotTitle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(browseLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotTitle);
        return string.Format(CultureInfo.CurrentCulture, BrowseActionCompositeFormat, browseLabel, slotTitle);
    }

    private void SlotDragOver_OnDragOver(object? sender, DragEventArgs e)
    {
        if (!Display.CanSelectFile)
        {
            DropZoneDragState.SetActive(sender, isActive: false);
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        DropZoneDragState.SetActive(sender, DropZoneDragState.ApplyFileDropEffect(e));
    }

    private void DropZone_OnDragLeave(object? sender, DragEventArgs e)
    {
        DropZoneDragState.SetActive(sender, isActive: false);
    }

    private void SlotDrop_OnDrop(object? sender, DragEventArgs e)
    {
        UiEvents.Run(this, () => DropSlotFileAsync(sender, e));
    }

    private async Task DropSlotFileAsync(object? sender, DragEventArgs e)
    {
        DropZoneDragState.SetActive(sender, isActive: false);

        if (!Display.CanSelectFile || Display.SelectionId is not { } slotId ||
            ShellViewModel is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (DropZoneDragState.GetSingleLocalFile(e, viewModel) is { } path)
        {
            await viewModel.WorkflowSession.SetSlotFileAsync(slotId, path);
        }
    }

    private void BrowseButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, BrowseSlotFileAsync);
    }

    private async Task BrowseSlotFileAsync()
    {
        if (Display.CanSelectFile && Display.SelectionId is { } slotId)
        {
            await FirmwareFilePickerDialogs.BrowseSlotAsync(
                this, slotId, () => FormatBrowseActionLabel(BrowseLabel, Display.Title), PickFirmwareFileAsync);
        }
    }
}
