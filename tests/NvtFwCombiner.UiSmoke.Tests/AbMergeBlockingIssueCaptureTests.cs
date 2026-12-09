// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures the AB Merge page while a pre-compilation input issue blocks Build.</summary>
public sealed class AbMergeBlockingIssueCaptureTests
{
    /// <summary>A zero TPA IC count blocks Build; the capture shows the input cards and the Issues list.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CaptureAbMergeBlockingIssue(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1920, 1080, dark, chinese);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        FirmwareSlotViewModel a = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        byte[] bytesA = await File.ReadAllBytesAsync(a.FilePath!, TestContext.Current.CancellationToken);
        bytesA[0x36017] = 0;
        await host.Shell.WorkflowSession.SetSlotFileAsync(a.SlotId,
            workspace.Write("blocking-a.bin", bytesA), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        host.Render();
        host.Capture($"abissue-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}");
    }

    /// <summary>A cascade IC Count mismatch blocks DP_AB too; the capture shows its card after a language change.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CaptureAbMergeCascadeCountMismatch(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1920, 1080, dark, false);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        FirmwareSlotViewModel a = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        FirmwareSlotViewModel b = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-b-input");
        byte[] bytesA = await File.ReadAllBytesAsync(a.FilePath!, TestContext.Current.CancellationToken);
        byte[] bytesB = await File.ReadAllBytesAsync(b.FilePath!, TestContext.Current.CancellationToken);
        (bytesA[0x36017], bytesB[0x36017]) = (2, 3);
        host.Shell.WorkflowSession.SelectedNumber = "cascade";
        await host.Shell.WorkflowSession.SetSlotFileAsync(a.SlotId,
            workspace.Write("cascade-a.bin", bytesA), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(b.SlotId,
            workspace.Write("cascade-b.bin", bytesB), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";

        Assert.False(host.Shell.Merge.CanBuildMerge);
        host.Render();
        host.Capture($"abcascade-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}");
    }
}
