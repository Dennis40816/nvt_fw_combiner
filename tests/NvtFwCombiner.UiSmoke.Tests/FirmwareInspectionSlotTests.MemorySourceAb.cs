using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>The canonical AB map has command/code regions, not invented customer-information roles.</summary>
    [Fact]
    public async Task AbMemorySourceDoesNotInventCustomerInformationFromCmiNames()
    {
        using var workspace = TempWorkspace.Create("nfc-memory-ab-source");
        MainWindowViewModel vm = PrepareAbSameTpViewModel();
        string dpPath = workspace.Write("dp.bin", new byte[0x80000]);
        await vm.WorkflowSession.SetSlotFileAsync(CompositionAddressSpaceIds.DpAbInput, dpPath, TestContext.Current.CancellationToken);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(vm.Merge.OutputLayout.Current.Panel);
        OutputLayoutNodeViewModel dp = Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == CompositionAddressSpaceIds.DpAbInput);
        Assert.Equal("DP AB", dp.DisplayName);
        Assert.Contains(new MemoryRegionFact("From", "DP AB"), dp.Facts);
        Assert.StartsWith("DP AB, ", dp.AccessibleName, StringComparison.Ordinal);
        Assert.DoesNotContain(panel.Layout!.AfterSegments, segment => segment.ContentRole == MemoryContentRole.CustomerInformation);
    }
}
