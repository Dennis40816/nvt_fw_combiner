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

/// <summary>Checks the shared error marker through the real card and pointer tooltip.</summary>
internal static class FirmwareSlotCardAssertions
{
    internal static async Task ErrorUsesTooltipAsync(Window window, FirmwareSlotViewModel slot,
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
        Assert.False(detail.IsVisible);
        Assert.DoesNotContain(card.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text?.Contains(sentence, StringComparison.Ordinal) == true);
        marker.BringIntoView();
        render();
        Assert.True(ToolTip.GetServiceEnabled(marker));
        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        Point center = marker.TranslatePoint(new(marker.Bounds.Width / 2, marker.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center, RawInputModifiers.None);
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (!ToolTip.GetIsOpen(marker) && elapsed.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            render();
        }
        Assert.True(marker.IsPointerOver);
        Assert.True(ToolTip.GetIsOpen(marker));
        ToolTip tooltip = Assert.IsType<ToolTip>(ToolTip.GetTip(marker));
        Assert.Contains(tooltip.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text?.Contains(sentence, StringComparison.Ordinal) == true);
        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        render();
    }
}
