using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>The selected Normal CtrlRAM input keeps its color and reports a replacement.</summary>
    [Fact]
    public void NormalCtrlRamShowsItsReplacementResult()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-memory-pattern");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.SetSlotFile(
            CompositionSlotIds.ReplaceBase,
            workspace.Write("reference.bin", ShellViewModelTestBase.ReadCtrlRamReference()));
        viewModel.SetSlotFile(
            "replace-ctrlram-normal",
            workspace.Write("replacement.bin", ShellViewModelTestBase.ReadCtrlRamNormalSource()));

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Replace.OutputLayout.Current.Panel);
        OutputLayoutNodeViewModel normal = Assert.Single(panel.Nodes);
        Assert.Equal("Normal CtrlRAM", normal.DisplayName);
        Assert.Equal("NfcMemoryCtrlRamNormalFillBrush", normal.FillBrushKey);
        Assert.Contains(new MemoryRegionFact("Result", "Replaced"), normal.Facts);
        Assert.StartsWith("Normal CtrlRAM, ", normal.AccessibleName, StringComparison.Ordinal);
    }
}
