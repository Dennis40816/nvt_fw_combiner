// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Final Standard Merge source labels in the shared memory display.</summary>
public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Loaded TP owns the TP range in rows and assistive details in both languages.</summary>
    [Theory]
    [InlineData("English")]
    [InlineData("Traditional Chinese")]
    public async Task StandardCoverageShowsLoadedTpAsFinalSource(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        using TempWorkspace workspace = TempWorkspace.Create("overlay-loaded-tp-labels");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        byte[] dp = new byte[0x40000];
        dp.AsSpan(0xA000, 0x2D000).Fill(0xFF);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "merge-dp", workspace.Write("dp.bin", dp), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "merge-tp", workspace.Write("tp.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102)),
            TestContext.Current.CancellationToken);
        viewModel.SelectedLanguage = language;

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Merge.OutputLayout.Current.Panel);
        OutputLayoutNodeViewModel tp = Assert.Single(panel.Nodes, node => node.Node.File == MemoryArtifactKind.Tp);
        Assert.Equal("TP BIN", tp.DisplayName);
        Assert.Equal("NfcMemoryTpFillBrush", tp.FillBrushKey);
        Assert.Equal("0x0A000–0x36FFF", tp.AddressText);
        Assert.StartsWith("TP BIN, 0x0A000–0x36FFF, 180 KiB", tp.AccessibleName, StringComparison.Ordinal);
        Assert.Contains(new MemoryRegionFact(language == "English" ? "From" : "來源", "TP BIN"), tp.Facts);
    }
}
