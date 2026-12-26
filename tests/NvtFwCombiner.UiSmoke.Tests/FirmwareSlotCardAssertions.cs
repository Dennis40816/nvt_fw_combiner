// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks that the real card keeps only its error marker and firmware facts.</summary>
internal static class FirmwareSlotCardAssertions
{
    internal static async Task ErrorMarkerOnlyAsync(Window window, FirmwareSlotViewModel slot,
        string sentence, Action render)
    {
        FirmwareSlotCard card = Assert.Single(window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            control => ReferenceEquals(control.DataContext, slot) && control.IsEffectivelyVisible);
        ToggleButton marker = Assert.Single(card.GetVisualDescendants().OfType<ToggleButton>(),
            control => control.Classes.Contains("slotStateAction"));
        TextBlock detail = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
            control => control.Classes.Contains("slotStateDetail"));
        Assert.True(slot.IsSemanticStateError);
        Assert.Contains("error", marker.Classes);
        Assert.True(marker.IsEffectivelyVisible);
        if (slot.ListedMessage is { } message)
        {
            Assert.False(detail.IsVisible);
            Assert.DoesNotContain(marker.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible);
            Assert.True(ToolTip.GetServiceEnabled(marker));
            ToolTip compact = Assert.IsType<ToolTip>(ToolTip.GetTip(marker));
            // Only a focus change opens the tooltip, so leave the marker first when it already has focus.
            Button other = card.GetVisualDescendants().OfType<Button>().First(button =>
                !ReferenceEquals(button, marker) && button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
            Assert.True(other.Focus(NavigationMethod.Tab));
            Assert.True(marker.Focus(NavigationMethod.Tab));
            render();
            Assert.True(ToolTip.GetIsOpen(marker));
            Assert.Contains(compact.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == message.Tooltip);
            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            Point point = marker.TranslatePoint(new(marker.Bounds.Width / 2, marker.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            await Task.Delay(300, TestContext.Current.CancellationToken);
            render();
            Assert.True(marker.IsPointerOver);
            Assert.True(ToolTip.GetIsOpen(marker));
            Assert.Contains(compact.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == message.Tooltip);
            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            ToolTip.SetIsOpen(marker, false);
            return;
        }
        string? markerText = Assert.Single(marker.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("firmwareSlotStatus")).Text;
        // A Chinese window must not show the English marker.
        ShellLanguage language = ShellTextResources.LanguageFromPreference(
            Assert.IsType<MainWindowViewModel>(window.DataContext).SelectedLanguage);
        Assert.Equal(ShellTextResources.For(language).FirmwareSlotErrorLabel, markerText);
        Assert.False(detail.IsVisible);
        Assert.DoesNotContain(card.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text?.Contains(sentence, StringComparison.Ordinal) == true);
        marker.BringIntoView();
        render();
        ToolTip tooltip = Assert.IsType<ToolTip>(ToolTip.GetTip(marker));
        Assert.False(Assert.IsType<StackPanel>(tooltip.Content).IsVisible);
        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        Point center = marker.TranslatePoint(new(marker.Bounds.Width / 2, marker.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center, RawInputModifiers.None);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        render();
        Assert.True(marker.IsPointerOver);
        Assert.DoesNotContain(tooltip.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text?.Contains(sentence, StringComparison.Ordinal) == true);
        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        render();
    }

    /// <summary>Checks that the real card keeps an error reason that Issues does not list.</summary>
    internal static void ReasonShown(Window window, FirmwareSlotViewModel slot)
    {
        FirmwareSlotCard card = Assert.Single(window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            control => ReferenceEquals(control.DataContext, slot) && control.IsEffectivelyVisible);
        ToggleButton marker = Assert.Single(card.GetVisualDescendants().OfType<ToggleButton>(),
            control => control.Classes.Contains("slotStateAction"));
        TextBlock detail = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
            control => control.Classes.Contains("slotStateDetail"));
        Assert.True(slot.IsSemanticStateError);
        Assert.False(slot.IsIssueListed);
        Assert.True(detail.IsEffectivelyVisible);
        Assert.False(string.IsNullOrWhiteSpace(detail.Text));
        Assert.Equal(slot.SemanticStateText, detail.Text);
        ToolTip tooltip = Assert.IsType<ToolTip>(ToolTip.GetTip(marker));
        Assert.True(Assert.IsType<StackPanel>(tooltip.Content).IsVisible);
    }
}
