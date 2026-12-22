using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Optional vendor settings using the dialog's shared controls and theme roles.</summary>
public sealed partial class VendorOptionsSection : UserControl
{
    /// <summary>Initializes the vendor rows and releases the session when the dialog leaves the visual tree.</summary>
    public VendorOptionsSection()
    {
        InitializeComponent();
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void VendorChoice_OnTemplateApplied(object? sender, TemplateAppliedEventArgs args)
    {
        if (args.NameScope.Find<Popup>("PART_Popup") is { } popup)
        {
            popup.Placement = PlacementMode.TopEdgeAlignedLeft;
        }
    }

    private void VendorToggle_OnIsCheckedChanged(object? sender, RoutedEventArgs args)
    {
        ReadBackAcceptedValue(sender, ToggleButton.IsCheckedProperty, static setting => setting.ToggleValue);
    }

    private void VendorMethod_OnSelectionChanged(object? sender, SelectionChangedEventArgs args)
    {
        ReadBackAcceptedValue(sender, SelectingItemsControl.SelectedItemProperty, static setting => setting.SelectedChoice);
    }

    // A refused write leaves the accepted value unchanged, so the binding publishes nothing back to the control.
    private static void ReadBackAcceptedValue(
        object? sender, AvaloniaProperty property, Func<VendorSettingViewModel, object?> accepted)
    {
        if (sender is Control control)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (control.DataContext is VendorSettingViewModel setting)
                {
                    control.SetCurrentValue(property, accepted(setting));
                }
            });
        }
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs args)
    {
        (DataContext as VendorOptionsViewModel)?.Close(restore: true);
    }
}
