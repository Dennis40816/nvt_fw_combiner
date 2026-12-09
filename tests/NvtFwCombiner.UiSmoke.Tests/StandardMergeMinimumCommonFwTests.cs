// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the minimum Common FW rejection on the production Standard Merge page.</summary>
public sealed class StandardMergeMinimumCommonFwTests
{
    /// <summary>A below-minimum TP blocks Build and exposes the minimum on its input card in both languages.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BelowMinimumCommonFwBlocksBuildAndShowsMinimumOnMergePage(bool chinese)
    {
        using var workspace = TempWorkspace.Create("merge-minimum-common-fw");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        using var golden = StandardMergeGoldenManifest.Load();
        System.Text.Json.JsonElement inputs = golden.CaseByIc("51926").GetProperty("inputs");
        byte[] canonicalTp = File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("tp-input")));
        // Keep canonical header/content and relocate its final FWConfig block to the NT51925 Bootstrap fixture position.
        byte[] tp = canonicalTp[..0x30000];
        canonicalTp.AsSpan(canonicalTp.Length - 0x1000, 0x1000).CopyTo(tp.AsSpan(0x2F000));
        tp[0x2F000 + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 0;
        tp[0x2F000 + FirmwareConfigLayout.CommonFwMinorVersionOffset] = 9;
        tp[0x2F000 + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = 9;
        host.Shell.WorkflowSession.SelectedIc = "NT51925";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            workspace.Write("dp.bin", File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("dp-input")))),
            TestContext.Current.CancellationToken);
        string tpPath = workspace.Write("tp-common-fw-0.9.9.bin", tp);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp, tpPath,
            TestContext.Current.CancellationToken);
        await host.SettleAsync();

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
        if (chinese)
        {
            Assert.Matches(@"\p{IsCJKUnifiedIdeographs}", issue.Summary);
        }
        else
        {
            Assert.Equal(message, issue.Summary);
        }
        foreach (bool useChinese in new[] { false, true, false })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            await FirmwareSlotCardAssertions.ErrorUsesTooltipAsync(host.Window, slot, slot.IssueCard!.Summary, host.Render);
        }
    }
}
