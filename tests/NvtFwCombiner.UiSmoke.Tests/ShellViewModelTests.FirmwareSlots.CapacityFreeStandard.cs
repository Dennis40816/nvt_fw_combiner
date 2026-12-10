// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>The production memory projection follows the accepted output extent instead of metadata template capacity.</summary>
    [Theory]
    [InlineData("NT51950", "51950", 0x60000)]
    [InlineData("NT51951", "51951", 0x60000)]
    public async Task CapacityFreeStandardMemoryLayoutUsesActualOutputLength(string ic, string goldenIc, int length)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(goldenIc);
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        using TempWorkspace workspace = TempWorkspace.Create("capacity-free-standard-memory");
        JsonElement goldenCase = golden.CaseByIc(goldenIc);
        byte[] original = File.ReadAllBytes(golden.ManifestPath(goldenCase.GetProperty("inputs").GetProperty("dp-input")));
        byte[] dp = new byte[length];
        Array.Fill(dp, (byte)0xFF);
        original.AsSpan(0, Math.Min(original.Length, length)).CopyTo(dp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", File.ReadAllBytes(
            golden.ManifestPath(goldenCase.GetProperty("inputs").GetProperty("tp-input"))));
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = ic;

        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, dpPath, TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp, tpPath, TestContext.Current.CancellationToken);

        Assert.True(shell.Merge.CanBuildMerge);
        MemoryLayoutSnapshot memory = Assert.IsType<MemoryLayoutSnapshot>(shell.Merge.OutputLayout.Current.Layout);
        Assert.Equal(length, memory.Capacity);
        Assert.NotNull(shell.Merge.OutputLayout.Current.Panel);
        Assert.Equal(dp, File.ReadAllBytes(dpPath));
    }
}
