// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the minimum Common FW rejection on the production Standard Merge page.</summary>
public sealed class StandardMergeMinimumCommonFwTests
{
    /// <summary>A below-minimum TP has one Issues reason and one shared blocked count in either language.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BelowMinimumCommonFwBlocksBuildAndShowsMinimumOnMergePage(bool chinese)
    {
        using var workspace = TempWorkspace.Create("merge-minimum-common-fw");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        string tpPath = await LoadBelowMinimumAsync(host, workspace);

        FirmwareSlotViewModel slot = host.Shell.Merge.MergeTpSlot;
        Assert.Equal(tpPath, slot.FilePath);
        Assert.True(slot.IsInputInspectionBlocking);
        Assert.True(slot.BlocksBuild);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.True(build.IsEffectivelyVisible);
        Assert.False(build.IsEnabled);
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            control => ReferenceEquals(control.DataContext, slot) && control.IsEffectivelyVisible);
        ToggleButton state = Assert.Single(card.GetVisualDescendants().OfType<ToggleButton>(),
            control => control.Classes.Contains("slotStateAction"));
        Assert.True(state.Focus(NavigationMethod.Tab));
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        host.Render();
        TextBlock detail = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
            control => control.Classes.Contains("slotStateDetail"));
        Assert.False(detail.IsEffectivelyVisible);
        TestContext.Current.TestOutputHelper!.WriteLine($"{(chinese ? "zh-TW" : "en")}: {detail.Text}");
        const string code = "profile.v2.compile.common-fw-version-below-minimum";
        const string message = "TP FWConfig Common FW version must be at least 1.0.0.";
        Assert.Contains("1.0.0", detail.Text, StringComparison.Ordinal);
        // A raw compiler diagnostic does not satisfy the requested user-facing feedback.
        Assert.DoesNotContain(code, detail.Text, StringComparison.Ordinal);
        IssueCardViewModel issue = Assert.IsType<IssueCardViewModel>(slot.IssueCard);
        Assert.Equal(chinese ? "TP 的 Common FW 版本太舊。" : "The TP Common FW version is too old.", issue.Summary);
        Assert.Equal(chinese
            ? $"tp-common-fw-0.9.9.bin · 需要 1.0.0 以上版本。{Environment.NewLine}請改選其他 {slot.Title} 檔案。"
            : $"tp-common-fw-0.9.9.bin · Version 1.0.0 or later is required.{Environment.NewLine}Select a different {slot.Title} file.", issue.Action);
        foreach (bool useChinese in new[] { chinese, !chinese, chinese })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            IssueList list = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueList>(),
                control => control.Name == "MergeIssues");
            IssueListModel model = Assert.IsType<IssueListModel>(list.Model);
            IssueListItem item = Assert.Single(model.Issues);
            Assert.Equal(IssueListSeverity.Error, item.Severity);
            Assert.Equal(useChinese ? "TP FWConfig 的 Common FW 版本必須至少為 1.0.0。" : message, item.Sentence);
            Assert.Equal(1, model.ErrorCount);
            list.SelectedKey = item.Key;
            list.BringIntoView();
            host.Render();
            Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == item.Sentence);
            Assert.Equal(1, host.Model.ErrorCount);
            string blocked = useChinese ? "有 1 個輸入問題阻擋建置" : "Blocked by 1 input issue";
            Assert.Equal(blocked, host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            Assert.Equal(blocked, host.Shell.Merge.MergeReadinessStatus);
            Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text?.Contains(item.Sentence, StringComparison.Ordinal) == true);
            await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, slot.IssueCard!.Summary, host.Render);
        }
    }

    /// <summary>An input error that Issues does not list keeps its reason on its card and in the layout, and is counted.</summary>
    [AvaloniaFact]
    public async Task UnlistedInputErrorKeepsItsReasonBesideListedOne()
    {
        using var workspace = TempWorkspace.Create("merge-minimum-common-fw-unlisted");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        _ = await LoadBelowMinimumAsync(host, workspace);
        FirmwareSlotViewModel tp = host.Shell.Merge.MergeTpSlot;
        FirmwareSlotViewModel dp = Assert.Single(host.Shell.Merge.MergeSlots,
            static slot => slot.SlotId == CompositionSlotIds.MergeDp);
        // A changed file is not read again, so Issues has no reason for it.
        dp.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "DP BIN changed while it was checked.",
            availabilityIssue: MemoryInputAvailabilityIssue.ContentChanged);
        host.Shell.Merge.RefreshMergeMemoryMapState(refreshAuthoring: false);
        host.Render();

        Assert.Equal(1, host.Shell.Merge.Issues.Projection.Model!.ErrorCount);
        FirmwareSlotCardAssertions.ReasonShown(host.Window, dp);
        await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, tp, tp.IssueCard!.Summary, host.Render);
        Assert.Equal(2, host.Model.ErrorCount);
        Assert.Equal("Blocked by 1 input issue", host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == dp.OutputLayoutErrorText);
    }

    /// <summary>Loads golden DP and a TP whose Common FW 0.9.9 is below the 1.0.0 minimum.</summary>
    private static Task<string> LoadBelowMinimumAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace)
    {
        return LoadNt51925Async(host, workspace, [0, 9, 9]);
    }

    /// <summary>
    /// Loads an NT51925 TP with the given Common FW major, minor and additional version. The golden DP selection before
    /// it is ignored, because that slot accepts a file only after the TP.
    /// </summary>
    internal static async Task<string> LoadNt51925Async(MergeOutputLayoutTestHost host, TempWorkspace workspace,
        byte[] commonFw)
    {
        using var golden = StandardMergeGoldenManifest.Load();
        System.Text.Json.JsonElement inputs = golden.CaseByIc("51926", "nt51926-gen-flash").GetProperty("inputs");
        byte[] canonicalTp = File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("tp-input")));
        // Keep canonical header/content and relocate its final FWConfig block to the NT51925 Bootstrap fixture position.
        byte[] tp = canonicalTp[..0x30000];
        canonicalTp.AsSpan(canonicalTp.Length - 0x1000, 0x1000).CopyTo(tp.AsSpan(0x2F000));
        tp[0x2F000 + FirmwareConfigLayout.CommonFwMajorVersionOffset] = commonFw[0];
        tp[0x2F000 + FirmwareConfigLayout.CommonFwMinorVersionOffset] = commonFw[1];
        tp[0x2F000 + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = commonFw[2];
        host.Shell.WorkflowSession.SelectedIc = "NT51925";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            workspace.Write("dp.bin", File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("dp-input")))),
            TestContext.Current.CancellationToken);
        string tpPath = workspace.Write($"tp-common-fw-{commonFw[0]}.{commonFw[1]}.{commonFw[2]}.bin", tp);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp, tpPath,
            TestContext.Current.CancellationToken);
        await host.SettleAsync();
        return tpPath;
    }
}
