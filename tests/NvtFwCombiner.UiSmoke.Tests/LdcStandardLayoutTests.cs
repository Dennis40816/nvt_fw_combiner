// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks the common Standard Merge LDC windows without subdividing LDC content.</summary>
public sealed class LdcStandardLayoutTests
{
    /// <summary>Both capacities and TP counts show the same named windows in either language.</summary>
    [Theory]
    [InlineData(0x80000, 1, false)]
    [InlineData(0x80000, 2, false)]
    [InlineData(0x80000, 1, true)]
    [InlineData(0x80000, 2, true)]
    [InlineData(0x100000, 1, false)]
    [InlineData(0x100000, 2, false)]
    [InlineData(0x100000, 1, true)]
    [InlineData(0x100000, 2, true)]
    public async Task StandardLayoutNamesOnlyCommonLdcWindows(int size, byte count, bool withLdc)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51951";
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            workspace.Write("dp.bin", new byte[size]), TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            workspace.Write("tp.bin", CreateUiAbFormatTpImage(0x84, count)), TestContext.Current.CancellationToken);
        if (withLdc)
        {
            await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeLdc,
                workspace.Write("ldc.bin", new byte[0x5E000]), TestContext.Current.CancellationToken);
        }

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(shell.Merge.OutputLayout.Current.Panel);
        MemoryLayoutSnapshot layout = Assert.IsType<MemoryLayoutSnapshot>(panel.Layout);
        Assert.Equal(withLdc, layout.InputAreas.Values.Any(static input => input.ArtifactKind == MemoryArtifactKind.Ldc));
        OutputLayoutNodeViewModel[] windows = [.. panel.Nodes.SelectMany(static root => root.Children)
            .Where(static child => child.Node.Declaration?.Owner == FirmwareRegionOwner.Ldc)
            .OrderBy(static child => child.Node.Ranges[0].Start)];
        Assert.Equal(["ldc-primary-low", "ldc-primary-high"],
            windows.Select(static child => child.Node.Declaration!.RegionId));
        Assert.Equal([new ByteRange(0x41000, 0x1000), new ByteRange(0x43000, 0x1B000)],
            windows.SelectMany(static child => child.Node.Ranges));
        Assert.All(windows, static child =>
        {
            Assert.Equal("Ldc Primary", child.DisplayName);
            Assert.Empty(child.Children);
        });
        shell.SelectedLanguage = "Traditional Chinese";
        OutputLayoutPanelModel localized = Assert.IsType<OutputLayoutPanelModel>(shell.Merge.OutputLayout.Current.Panel);
        Assert.Equal(["Ldc Primary", "Ldc Primary"], localized.Nodes.SelectMany(static root => root.Children)
            .Where(static child => child.Node.Declaration?.Owner == FirmwareRegionOwner.Ldc)
            .Select(static child => child.DisplayName));
    }
}
