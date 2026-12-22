using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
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

    internal Func<IStorageProvider, ShellTextResources, Task<string?>> PickOpenRuleAsync { get; set; } =
        FirmwareFilePickerDialogs.PickOpenRuleAsync;
    internal Func<IStorageProvider, ShellTextResources, string, Task<string?>> PickSaveRuleAsync { get; set; } =
        FirmwareFilePickerDialogs.PickSaveRuleAsync;

    private void CancelOpen_OnClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        FlyoutBase.GetAttachedFlyout(OpenRuleButton)!.Hide();
    }

    private void RuleAction_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, () => RunRuleActionAsync(sender, e));
    }

    private async Task RunRuleActionAsync(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MergePresentationViewModel merge || TopLevel.GetTopLevel(this) is not { } window)
        {
            return;
        }

        RuleFileAction action = sender is Button ? RuleFileAction.Open : sender == SaveRuleItem ? RuleFileAction.Save : RuleFileAction.SaveAs;
        string? actionPath = null;
        try
        {
            if (sender is Button)
            {
                if (sender != OpenRuleButton)
                {
                    e.Handled = true;
                    FlyoutBase.GetAttachedFlyout(OpenRuleButton)!.Hide();
                }
                else if (merge.WouldDiscardRuleRows)
                {
                    FlyoutBase.ShowAttachedFlyout(OpenRuleButton);
                    return;
                }
                if (await PickOpenRuleAsync(window.StorageProvider, merge.Text) is { } path)
                {
                    actionPath = path;
                    _ = await merge.OpenRuleAsync(path);
                }
            }
            else if (sender == SaveRuleItem && merge.CanSaveRule)
            {
                _ = await merge.SaveRuleAsync();
            }
            else if (await PickSaveRuleAsync(window.StorageProvider, merge.Text, merge.SuggestedRuleFileName) is { } destination)
            {
                actionPath = destination;
                _ = await merge.SaveRuleAsAsync(destination);
            }
        }
        catch (OperationCanceledException)
        {
            // Some storage providers signal picker cancellation with an exception.
        }
        catch (Exception)
        {
            merge.Issues.SetRuleActionFailure(action, actionPath);
        }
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
