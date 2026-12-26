using Avalonia.Headless.XUnit;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Cascade Replace presents the DiffDLM input once with its own color and result.</summary>
    [AvaloniaFact]
    public async Task CascadeReplacePublishesOneDiffDlmInput()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        await CtrlRamCascadeMemoryLayoutTests.LoadCascadeAsync(shell, "NT51951");

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(shell.Replace.OutputLayout.Current.Panel);
        OutputLayoutNodeViewModel diff = Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == "replace-ctrlram-diff");
        Assert.Equal("DiffDLM", diff.DisplayName);
        Assert.Equal("NfcMemoryDiffDlmFillBrush", diff.FillBrushKey);
        Assert.Contains(new MemoryRegionFact("From", "DiffDLM"), diff.Facts);
        Assert.Contains(new MemoryRegionFact("Result", "Replaced"), diff.Facts);
        Assert.StartsWith("DiffDLM, ", diff.AccessibleName, StringComparison.Ordinal);
    }
}
