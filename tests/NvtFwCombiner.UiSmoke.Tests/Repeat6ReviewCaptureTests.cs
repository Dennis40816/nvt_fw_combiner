// Copyright (c) 2026 Dennis Liu. All rights reserved.
#pragma warning disable CA2000 // Retain scratch workspaces: disposal would delete files outside this worktree.
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures blocking inputs for repeat6 review without pinning issue presentation text.</summary>
public sealed class Repeat6ReviewCaptureTests
{
    /// <summary>Captures the cascade TPA/TPB IC Count mismatch on the AB Merge page.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CaptureAbCascade(bool dark, bool chinese)
    {
        TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 1000, dark, chinese);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        FirmwareSlotViewModel a = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        FirmwareSlotViewModel b = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-b-input");
        byte[] bytesA = await File.ReadAllBytesAsync(a.FilePath!, TestContext.Current.CancellationToken);
        byte[] bytesB = await File.ReadAllBytesAsync(b.FilePath!, TestContext.Current.CancellationToken);
        bytesA[0x36017] = 2;
        bytesB[0x36017] = 3;
        bytesA[0x2220C] = 0x97;
        bytesB[0x2220C] = 0x97;
        host.Shell.WorkflowSession.SelectedNumber = "cascade";
        await host.Shell.WorkflowSession.SetSlotFileAsync(a.SlotId,
            workspace.Write("blocking-a.bin", bytesA), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(b.SlotId,
            workspace.Write("blocking-b.bin", bytesB), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        RevealIssues(host.Window, "MergeIssues");
        host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Single(card => ReferenceEquals(card.DataContext, b)).BringIntoView();
        host.Capture($"r6-ab-cascade-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }

    /// <summary>Captures the public NT51950 TP Base with one trailing byte outside accepted lengths.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CaptureBaseLength(bool dark, bool chinese)
    {
        TempWorkspace workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1000, dark, chinese);
        await host.LoadCtrlRamAsync();
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51950-fw200-single-auto-prj-676-20260717");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "tp-input")));
        Array.Resize(ref reference, reference.Length + 1);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("invalid_length_base.bin", reference), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Replace.CanBuildReplace);
        RevealIssues(host.Window, "ReplaceIssues");
        host.Capture($"r6-base-length-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }

    /// <summary>Captures a readable Normal CtrlRAM alongside a nonexistent VN path on the TP Base.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CaptureVnMissing(bool dark, bool chinese)
    {
        TempWorkspace workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1000, dark, chinese);
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51951-fw200-single-auto-prj-695-20260718");
        host.Shell.WorkflowSession.SelectedIc = "NT51951";
        host.Shell.WorkflowSession.SelectedNumber = "single";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "tp-input")),
            TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal",
            CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "normal-ctrlram-input")),
            TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-vn",
            workspace.PathFor("missing-vn.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Replace.CanBuildReplace);
        RevealIssues(host.Window, "ReplaceIssues");
        _ = host.Shell.Replace.Issues.Projection.SelectSlot("replace-ctrlram-vn");
        host.Render();
        FirmwareSlotCard vn = host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Single(card => card.DataContext is FirmwareSlotViewModel { SlotId: "replace-ctrlram-vn" });
        vn.BringIntoView(new Rect(0, 0, vn.Bounds.Width, 100));
        host.Capture($"r6-vn-missing-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }

    /// <summary>Captures Standard Merge with Common FW 0.9.9 below the accepted minimum.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CaptureStandardMinimum(bool dark, bool chinese)
    {
        TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 1000, dark, chinese);
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc("51926").GetProperty("inputs");
        byte[] canonicalTp = File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("tp-input")));
        // Preserve the canonical header and relocate the final FWConfig block to the NT51925 fixture position.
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
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            workspace.Write("tp-common-fw-0.9.9.bin", tp), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        host.Shell.Merge.MergeTpSlot.IsSemanticStateDetailExpanded = true;
        RevealIssues(host.Window, "MergeIssues");
        host.Capture($"r6-std-minimum-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }

    private static void RevealIssues(Window window, string name)
    {
        IssueList list = window.GetVisualDescendants().OfType<IssueList>().Single(control => control.Name == name);
        list.SelectedKey = list.Model?.Issues is { Count: > 0 } issues ? issues[0].Key : null;
        window.UpdateLayout();
        list.BringIntoView();
        window.UpdateLayout();
    }
}
