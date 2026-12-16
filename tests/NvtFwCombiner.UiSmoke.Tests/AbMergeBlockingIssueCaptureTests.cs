// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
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
        foreach (bool useChinese in new[] { false, true, false })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            await AssertCascadeBlockingIssueAsync(host, useChinese);
        }
        host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";

        Assert.False(host.Shell.Merge.CanBuildMerge);
        host.Render();
        host.Capture($"abcascade-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}");
    }

    private static async Task AssertCascadeBlockingIssueAsync(MergeOutputLayoutTestHost host, bool chinese)
    {
        IssueList list = host.Window.GetVisualDescendants().OfType<IssueList>()
            .Single(static control => control.Name == "MergeIssues" && control.IsEffectivelyVisible);
        IssueListItem issue = Assert.Single(list.Model!.Issues);
        Assert.Equal("AB_TP_TOPOLOGY_MISMATCH", Assert.Single(issue.DetailLines));
        string chipCount = $"{host.Shell.Text.Get("MemorySourceLabel")} [0x36017, 0x36018)";
        Assert.Equal(["DP_AB BIN", "TPA BIN", "TPB BIN", $"TPA BIN · {chipCount}", $"TPB BIN · {chipCount}"], issue.LocationChips);
        Assert.Equal(1, list.Model.ErrorCount);
        Assert.Equal(1, host.Model.ErrorCount);
        string blocked = chinese ? "有 1 個輸入問題阻擋 Build" : "Blocked by 1 input issue";
        Assert.Equal(blocked, host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
        _ = Assert.Single(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == blocked);
        Assert.Empty(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.Children);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsVisible);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && (text.Text == issue.Sentence ||
                text.Text?.Contains(chinese ? "需要注意" : "needs attention", StringComparison.Ordinal) == true ||
                text.Text?.Contains(chinese ? "請檢查 DP_AB" : "Review and inspect", StringComparison.Ordinal) == true));
        string readiness = chinese ? "1 個輸入錯誤" : "1 input error(s)";
        Assert.Contains(readiness, host.Shell.Merge.MergeReadinessStatus, StringComparison.Ordinal);
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == host.Shell.Merge.MergeReadinessStatus);
        foreach (FirmwareSlotViewModel slot in host.Shell.Merge.MergeSlots)
        {
            Assert.True(slot.IsSemanticStateError);
            await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, issue.Sentence, host.Render);
        }
    }
}
