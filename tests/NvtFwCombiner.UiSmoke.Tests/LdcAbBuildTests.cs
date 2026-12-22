// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Builds the NT51951 AB image with a synthetic LDC through the Desktop view models.</summary>
public sealed class LdcAbBuildTests
{
    /// <summary>Synthetic build: Build AB with a selected LDC writes the complete image with the LDC windows.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SyntheticAbBuildWithSelectedLdcWritesTheLdcWindows(byte count)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51951";
        shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        byte[] dp = new byte[SyntheticAbLdcImage.Length];
        Array.Fill(dp, (byte)0x11);
        byte[] tpA = SyntheticAbLdcImage.MarkTp(CreateUiAbFormatTpImage(0x84, count), 0x22);
        byte[] tpB = SyntheticAbLdcImage.MarkTp(CreateUiAbFormatTpImage(0x84, count), 0x44);
        byte[] ldc = SyntheticAbLdcImage.CreateLdc(0xE1000);

        await shell.WorkflowSession.SetSlotFileAsync("dp-ab-input",
            workspace.Write("synthetic-dp.bin", dp), TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("tp-a-input",
            workspace.Write("synthetic-tp-a.bin", tpA), TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("tp-b-input",
            workspace.Write("synthetic-tp-b.bin", tpB), TestContext.Current.CancellationToken);
        byte[] withoutLdc = await BuildAsync(shell, workspace.PathFor("without-ldc/ab.bin"));
        await shell.WorkflowSession.SetSlotFileAsync("ldc-input",
            workspace.Write("synthetic-ldc.bin", ldc), TestContext.Current.CancellationToken);
        byte[] withLdc = await BuildAsync(shell, workspace.PathFor("with-ldc/ab.bin"));

        byte[] expected = SyntheticAbLdcImage.Assemble(dp, tpA, tpB, ldc, count);
        Assert.Equal(SyntheticAbLdcImage.Length, withLdc.Length);
        // Only the declared Combiner header words are not rebuilt from the inputs. The expectation takes them
        // from the build without LDC, so the LDC build must leave them unchanged.
        Assert.Equal(12, SyntheticAbLdcImage.CombinerHeaderWords.Sum(static word => word.Length));
        SyntheticAbLdcImage.CopyCombinerHeaderWords(withoutLdc, expected);
        Assert.Equal(expected, withLdc);
    }

    private static async Task<byte[]> BuildAsync(MainWindowViewModel shell, string destination)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.ConfirmLooseBuildAsync(destination);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        return await File.ReadAllBytesAsync(destination, TestContext.Current.CancellationToken);
    }
}
