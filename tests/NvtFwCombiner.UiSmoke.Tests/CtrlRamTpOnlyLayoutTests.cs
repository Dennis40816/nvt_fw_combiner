// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>N-31: single CtrlRAM Replace keeps a clear output layout around a TP FW Base.</summary>
public sealed class CtrlRamTpOnlyLayoutTests
{
    /// <summary>Both input orders resolve the same two targets in a fresh session.</summary>
    [AvaloniaTheory]
    [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717",
        "postbuild-normal-ctrlram", "postbuild-vn-ctrlram", false)]
    [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717",
        "postbuild-normal-ctrlram", "postbuild-vn-ctrlram", true)]
    [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718",
        "normal-ctrlram-input", "vn-ctrlram-input", false)]
    [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718",
        "normal-ctrlram-input", "vn-ctrlram-input", true)]
    public async Task TpFwBaseKeepsAClearOutputLayout(
        string ic, string caseId, string normal, string vn, bool baseFirst)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host =
            await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        host.Shell.WorkflowSession.SelectedIc = ic;
        host.Shell.WorkflowSession.SelectedNumber = "single";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;

        if (baseFirst)
        {
            await SelectAsync(CompositionSlotIds.ReplaceBase, "tp-input");
            AssertNotice("0 / 3 targets selected", OutputLayoutNoticeKind.Waiting);
        }
        await SelectAsync("replace-ctrlram-normal", normal);
        await SelectAsync("replace-ctrlram-vn", vn);
        if (!baseFirst)
        {
            Assert.False(host.Shell.Replace.ReplaceBaseSlot.HasFile);
            AssertNotice("2 / 3 targets selected", OutputLayoutNoticeKind.Waiting);
            Assert.DoesNotContain(
                host.Shell.Replace.ReplaceSlots, static slot => slot.IsSemanticStateError);
            await SelectAsync(CompositionSlotIds.ReplaceBase, "tp-input");
        }
        Assert.DoesNotContain(
            host.Shell.Replace.ReplaceSlots, static slot => slot.IsSemanticStateError);
        AssertNotice("2 / 3 targets selected", null);
        Assert.NotEmpty(host.Shell.Replace.CtrlRamFocusLanes);
        Assert.NotEmpty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        TextBlock notice = host.Window.BuildPart<TextBlock>("Replace", "OutputVerificationNotice");
        Assert.True(notice.Parent is Border { Background: ISolidColorBrush { Color.A: byte.MaxValue, Opacity: 1 } });

        await ClearAsync("replace-ctrlram-normal");
        await ClearAsync("replace-ctrlram-vn");
        Assert.True(host.Shell.Replace.ReplaceBaseSlot.HasFile);
        AssertNotice("0 / 3 targets selected", OutputLayoutNoticeKind.Waiting);

        async Task SelectAsync(string slotId, string artifactId)
        {
            string path = CanonicalGoldenTestData.ArtifactPath(
                CanonicalGoldenTestData.Artifact(fixture, artifactId));
            await host.Shell.WorkflowSession.SetSlotFileAsync(
                slotId, path, TestContext.Current.CancellationToken);
            await host.SettleAsync();
        }

        async Task ClearAsync(string slotId)
        {
            await host.Shell.WorkflowSession.ClearSlotFileAsync(
                slotId, TestContext.Current.CancellationToken);
            await host.SettleAsync();
        }

        void AssertNotice(string targets, OutputLayoutNoticeKind? expected)
        {
            Assert.Equal(targets, host.Shell.Replace.ReplaceSelectionCountLabel);
            Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, host.Model);
            Assert.Equal(expected, host.Model.Notice?.Kind);
        }
    }
}
