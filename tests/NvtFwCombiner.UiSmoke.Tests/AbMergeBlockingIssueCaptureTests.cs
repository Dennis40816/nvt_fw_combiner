// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Domain.Composition;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures the AB Merge page while a pre-compilation input issue blocks Build.</summary>
public sealed class AbMergeBlockingIssueCaptureTests
{
    /// <summary>Captures the primary complement mismatch using synthetic input bytes.</summary>
    [AvaloniaFact]
    public async Task CapturePrimaryInvalidMessage()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1920, 1080, false, true);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        byte[] bytes = new byte[0x40000];
        bytes[0x22200] = 0x02;
        bytes[0x22201] = 0xFC;
        bytes[0x2220C] = 0x97;
        bytes[0x36000] = 0x42;
        bytes[0x36001] = 0xBD;
        bytes[0x36017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(bytes, 0x36FFC);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-a-input", workspace.Write("tp-a.bin", bytes), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        IssueList list = host.Window.GetVisualDescendants().OfType<IssueList>()
            .Single(control => control.Name == "MergeIssues" && control.IsEffectivelyVisible);
        IssueListItem issue = Assert.Single(list.Model!.Issues);
        IssueMessage message = Assert.IsType<IssueMessage>(issue.Message);
        Assert.Equal("TPA 的 FW 版本與反碼對不上。", message.Headline);
        Assert.Equal("版本是 02，反碼應為 FD，讀到 FC", message.ValueSentence);
        Assert.Equal("tp-a.bin · 0x22200–0x22201", message.LocationText);
        Assert.Equal("請確認選對 TP BIN，或重新產生這個檔案。", message.Action);
        Assert.Empty(issue.LocationChips);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        AssertCodeOnHover();
        host.Capture("abprimary-collapsed");
        list.SelectedKey = issue.Key;
        host.Render();
        AssertCodeOnHover();
        host.Capture("abprimary-expanded");
        Button eye = Assert.Single(list.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible &&
            AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex");
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        IssueHexRangeViewModel hex = Assert.IsType<IssueHexRangeViewModel>(host.Shell.Merge.Issues.Projection.HexDialog);
        Assert.Equal(new ByteRange(0x22200, 16), hex.Range);
        Assert.Equal(["0x22200  FW 版本 02", "0x22201  反碼 FC，應為 FD"], hex.Marks.Select(mark => mark.Label));
        HexViewportRow row = Assert.Single(hex.ViewportSnapshot.Rows);
        Assert.Equal(16, row.Cells.Count);
        Assert.Equal(HexViewportCellDecoration.DiagnosticReference, row.Cells[0].Decorations);
        Assert.Equal(HexViewportCellDecoration.DiagnosticError, row.Cells[1].Decorations);
        Assert.Equal(0x02, row.Cells[0].PrimaryValue);
        Assert.Equal(0xFC, row.Cells[1].PrimaryValue);
        host.Capture("abprimary-hex");
        host.Shell.Merge.Issues.Projection.CloseHex();
        host.Render();
        FirmwareSlotViewModel a = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        Assert.Same(message, a.ListedMessage);
        await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, a, message.Headline, host.Render);
        ToggleButton marker = Assert.Single(host.Window.GetVisualDescendants().OfType<ToggleButton>(), button =>
            button.Classes.Contains("slotStateAction") && ReferenceEquals(button.DataContext, a));
        Point center = marker.TranslatePoint(new(marker.Bounds.Width / 2, marker.Bounds.Height / 2), host.Window)!.Value;
        host.Window.MouseMove(center, RawInputModifiers.None);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        host.Render();
        Assert.True(ToolTip.GetIsOpen(marker));
        host.Capture("abprimary-hover");
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        ToolTip.SetIsOpen(marker, false);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-a-input", workspace.Write("tp-a.bin", bytes[..0x22200]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        IssueMessage unresolved = Assert.Single(list.Model!.Issues).Message!;
        Assert.Equal("無法讀取 TPA 的 FWConfig。", unresolved.Headline);
        Assert.Null(unresolved.ValueSentence);
        Assert.Null(unresolved.EmphasizedValue);
        Assert.Equal("tp-a.bin", unresolved.LocationText);
        Assert.Null(unresolved.ViewInHex);
        Assert.DoesNotContain(list.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible &&
            AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex");
        host.Capture("abprimary-unresolved");
        host.Shell.SelectedLanguage = "English";
        host.Render();
        IssueMessage english = Assert.Single(list.Model!.Issues).Message!;
        Assert.Equal("Cannot read FWConfig from TPA.", english.Headline);
        Assert.Null(english.ValueSentence);
        Assert.Null(english.ViewInHex);
        Assert.Equal("Check that you selected the right TP BIN, or generate this file again.", english.Action);

        void AssertCodeOnHover()
        {
            Button issueRow = Assert.Single(list.GetVisualDescendants().OfType<Button>(), button => (button.CommandParameter as string) == issue.Key);
            Assert.Equal("AB_FORMAT_PRIMARY_INVALID", ToolTip.GetTip(issueRow));
            Assert.DoesNotContain(issueRow.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == "AB_FORMAT_PRIMARY_INVALID");
        }
    }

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
