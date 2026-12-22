// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks declared LDC names in the published NT51951 AB output layout.</summary>
public sealed class LdcAbLayoutTests
{
    /// <summary>Both formats retain named LDC geometry regardless of the selected content source.</summary>
    [Theory]
    [InlineData(0x84, 1, false)]
    [InlineData(0x84, 2, false)]
    [InlineData(0x84, 1, true)]
    [InlineData(0x84, 2, true)]
    [InlineData(0x97, 1, false)]
    [InlineData(0x97, 2, false)]
    public async Task AbLayoutNamesOnlyDeclaredLdcAreas(byte format, byte count, bool withLdc)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51951";
        shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        byte[] tp = CreateUiAbFormatTpImage(format, count);
        await shell.WorkflowSession.SetSlotFileAsync("dp-ab-input",
            workspace.Write("dp.bin", new byte[0x100000]), TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("tp-a-input",
            workspace.Write("a.bin", tp), TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("tp-b-input",
            workspace.Write("b.bin", tp), TestContext.Current.CancellationToken);
        if (withLdc)
        {
            await shell.WorkflowSession.SetSlotFileAsync("ldc-input", Ab951VisualInputs.Ldc(workspace),
                TestContext.Current.CancellationToken);
        }

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(shell.Merge.OutputLayout.Current.Panel);
        MemoryLayoutSnapshot layout = Assert.IsType<MemoryLayoutSnapshot>(panel.Layout);
        Assert.Equal(withLdc, layout.InputAreas.Values.Any(static input => input.ArtifactKind == MemoryArtifactKind.Ldc));
        OutputLayoutNodeViewModel[] children = [.. panel.Nodes.SelectMany(static root => root.Children)];
        Assert.Equal(["Ldc Primary", "Ldc Backup"], children.Where(static child =>
            child.Node.Declaration?.Owner == FirmwareRegionOwner.Ldc).OrderBy(static child => child.Node.Ranges[0].Start)
            .Select(static child => child.DisplayName).Distinct());
        Assert.Equal([new ByteRange(0x41000, 0x1D000), new ByteRange(0xC0000, 0x21000)],
            MemoryLayoutNode.Merge(children.Where(static child => child.Node.Declaration?.Owner == FirmwareRegionOwner.Ldc)
                .SelectMany(static child => child.Node.Ranges)));
        ByteRange[] ldcWindows = !withLdc ? [] : count == 1
            ? [new(0x41000, 0x1000), new(0x43000, 0x1B000), new(0xC0000, 0x18000), new(0xDF000, 0x2000)]
            : [new(0x41000, 0x1D000), new(0xC0000, 0x18000), new(0xDF000, 0x2000)];
        Assert.Equal(ldcWindows, children.Where(static child => child.Node.File == MemoryArtifactKind.Ldc)
            .SelectMany(static child => child.Node.Ranges));
        Assert.DoesNotContain(children, static child => child.Node.Declaration?.RegionId == "a-dp-header-backup");
        Assert.All(children, static child => Assert.Empty(child.Children));
        Assert.All(panel.NodeRoots.Where(static root => root.Children.Count > 0), root => Assert.Equal(root.Ranges,
            MemoryLayoutNode.Merge(root.Children.SelectMany(static child => child.Ranges))));
    }
}
