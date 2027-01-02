// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Records the loaded Standard Merge input cards so their fact rows can be compared before and after a layout change.</summary>
public sealed class FirmwareSlotFactRowCaptureTests
{
    /// <summary>The same canonical NT51929 inputs and frame names are used before and after the change.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, 1280, 800)]
    [InlineData(false, true, 1280, 800)]
    [InlineData(true, false, 1280, 800)]
    [InlineData(true, true, 1280, 800)]
    [InlineData(false, false, 1920, 1080)]
    [InlineData(false, true, 1920, 1080)]
    public async Task CaptureStandardMergeInputCardFacts(bool dark, bool chinese, int width, int height)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, height, dark, chinese);
        await host.LoadStandardAsync();
        FirmwareSlotCard tp = host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Single(card => card.IsEffectivelyVisible &&
                card.DataContext is FirmwareSlotViewModel { SlotId: Domain.Composition.CompositionSlotIds.MergeTp });
        Assert.NotEmpty(((FirmwareSlotViewModel)tp.DataContext!).PrimaryFirmwareFacts);
        tp.BringIntoView();
        host.Render();
        host.Capture($"facts3-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}-{width}");
    }
}
