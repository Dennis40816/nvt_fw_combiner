// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks the selected LDC version on the actual localized Standard Merge page.</summary>
public sealed class Nt51951LdcVersionTests
{
    /// <summary>Only the selected LDC displays its two-digit version, with the existing fact-row control.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, 1, "80")]
    [InlineData(true, false, 2, "9F")]
    [InlineData(false, true, 2, "9F")]
    [InlineData(true, true, 1, "80")]
    public async Task SelectedLdcDisplaysItsLocalizedVersion(bool dark, bool chinese, byte count, string expected)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1440, 1200, dark, chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51951";
        byte[] dp = new byte[0x80000];
        Array.Fill(dp, (byte)0xFF);
        dp[0x5017] = 0x89;
        byte[] tp = CreateUiAbFormatTpImage(0x84, count);
        byte[] ldc = new byte[0x5E000];
        ldc[0x4320A] = 0x80;
        ldc[0x4420A] = 0x9F;
        await host.Shell.WorkflowSession.SetSlotFileAsync(Domain.Composition.CompositionSlotIds.MergeDp,
            workspace.Write("dp.bin", dp), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(Domain.Composition.CompositionSlotIds.MergeTp,
            workspace.Write("tp.bin", tp), TestContext.Current.CancellationToken);
        FirmwareSlotViewModel empty = host.Shell.Merge.MergeSlots.Single(static slot => slot.SlotId == Domain.Composition.CompositionSlotIds.MergeLdc);
        Assert.Empty(empty.FirmwareFacts);

        await host.Shell.WorkflowSession.SetSlotFileAsync(Domain.Composition.CompositionSlotIds.MergeLdc,
            workspace.Write("ldc.bin", ldc), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        FirmwareSlotViewModel selected = host.Shell.Merge.MergeSlots.Single(static slot => slot.SlotId == Domain.Composition.CompositionSlotIds.MergeLdc);
        FirmwareSlotFactViewModel fact = Assert.Single(selected.PrimaryFirmwareFacts);
        Assert.Equal(chinese ? "LDC 版本" : "LDC version", fact.Label);
        Assert.Equal(expected, fact.Value);
        Assert.DoesNotContain(selected.FirmwareFacts, static item => item.Label == "DP Version");
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => card.IsEffectivelyVisible && ReferenceEquals(card.DataContext, selected));
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == expected);
        host.Shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        Assert.Equal(chinese ? "LDC version" : "LDC 版本", Assert.Single(selected.PrimaryFirmwareFacts).Label);
        await host.Shell.WorkflowSession.ClearSlotFileAsync(Domain.Composition.CompositionSlotIds.MergeLdc,
            TestContext.Current.CancellationToken);
        Assert.Empty(host.Shell.Merge.MergeSlots.Single(static slot => slot.SlotId == Domain.Composition.CompositionSlotIds.MergeLdc).FirmwareFacts);
    }
}
