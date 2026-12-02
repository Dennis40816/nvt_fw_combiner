using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Hosts source cards in mapping order, including keyboard focus after edits.</summary>
public sealed partial class GeneralMergeSources : UserControl
{
    internal static readonly StyledProperty<ShellTextResources?> LabelsProperty =
        AvaloniaProperty.Register<GeneralMergeSources, ShellTextResources?>(nameof(Labels));
    internal ShellTextResources? Labels
    {
        get => GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }
    private static readonly StyledProperty<SourceCardTextResources> TextProperty =
        AvaloniaProperty.Register<GeneralMergeSources, SourceCardTextResources>(nameof(Text), new(ShellLanguage.English));
    internal SourceCardTextResources Text => GetValue(TextProperty);

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == LabelsProperty)
        {
            SetCurrentValue(TextProperty, new(Labels?.Language ?? ShellLanguage.English));
        }
    }

    /// <summary>Creates the source list and trailing add action.</summary>
    public GeneralMergeSources()
    {
        InitializeComponent();
    }

    private void AddSource_OnClick(object? sender, RoutedEventArgs e)
    {
        // Button.Click runs before its command; defer until the existing command has added the row.
        Dispatcher.UIThread.Post(() => FocusSource(int.MaxValue));
    }

    internal void FocusSource(int index)
    {
        Dispatcher.UIThread.Post(() =>
        {
            FirmwareSlotCard[] cards = [.. this.GetVisualDescendants().OfType<FirmwareSlotCard>()];
            if (cards.Length == 0) { return; }
            FirmwareSlotCard card = cards[Math.Min(index, cards.Length - 1)];
            card.BringIntoView();
            _ = card.FindControl<Button>("BrowseButton")!.Focus(NavigationMethod.Tab);
        }, DispatcherPriority.Loaded);
    }
}
