// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Inspection completion publishes current diagnostics to the production Replace panel.</summary>
public sealed class ReplaceOutputLayoutInspectionTests
{
    /// <summary>A sole invalid or unreadable Reference publishes its error count and complete blocked reason once.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SingleInvalidReferencePublishesItsErrorAndBlockedNoticeOnce(bool chinese, bool unreadable)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-single-invalid-reference");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        host.Render();
        Assert.All(host.Shell.Replace.ReplaceSlots, static slot => Assert.False(slot.HasFile));
        Assert.Equal(0, host.Model.ErrorCount);
        string path = unreadable ? workspace.PathFor("missing-reference.bin")
            : workspace.Write("one-byte-reference.bin", [0]);
        Task inspection = host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            path, TestContext.Current.CancellationToken);
        Assert.True(host.Shell.Replace.ReplaceBaseSlot.IsInputInspectionPending);
        OutputLayoutPublication pending = host.Shell.Replace.OutputLayout.Current;
        List<OutputLayoutPublication> completions = [];
        // Observe completion after synchronous selection/pending publication.
        host.Shell.Replace.OutputLayout.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            completions.Add(host.Shell.Replace.OutputLayout.Current);
        };

        await inspection;
        await host.SettleAsync();

        FirmwareSlotViewModel reference = host.Shell.Replace.ReplaceBaseSlot;
        Assert.True(reference.IsInputInspectionBlocking);
        Assert.True(reference.IsSemanticStateError);
        Assert.False(reference.IsInputInspectionPending);
        OutputLayoutPublication completed = Assert.Single(completions);
        Assert.NotSame(pending, completed);
        Assert.Same(completed.Panel, host.Model);
        Assert.Equal(1, host.Model.ErrorCount);
        Assert.Equal(0, host.Model.WarningCount);
        OutputLayoutNotice notice = Assert.IsType<OutputLayoutNotice>(host.Model.Notice);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, notice.Kind);
        Assert.Equal(completed.RangeLabel, notice.Title);
        Assert.Equal(Assert.Single(completed.Rows).Detail, notice.Reason);
        Assert.NotEmpty(notice.Reason);
        if (unreadable)
        {
            Assert.Contains(host.Shell.Text.FirmwareInspectionFailedTitle, notice.Reason, StringComparison.Ordinal);
        }
        Assert.True(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsVisible);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == notice.Reason);
        TextBlock issues = host.Panel.FindControl<TextBlock>("LayoutIssues")!;
        Assert.True(issues.IsEffectivelyVisible);
        Assert.Equal(chinese ? "1 則錯誤" : "1 error", issues.Text);
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        Assert.False(host.Shell.Replace.CanBuildReplace);
        Assert.All(host.Shell.Replace.ReplaceSlots.Where(slot => slot.SlotId != CompositionSlotIds.ReplaceBase),
            static slot => Assert.False(slot.HasFile));
    }

    /// <summary>General Reference inspection publishes its prerequisite once even when authoring invalidates its lifecycle.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralReferenceCompletionPublishesItsCurrentPrerequisiteOnce(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-general-reference");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        Task inspection = host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            golden.ExpectedOutputPath(golden.CaseByIc("51926")), TestContext.Current.CancellationToken);
        List<OutputLayoutPublication> completions = [];
        host.Shell.Replace.OutputLayout.PropertyChanged += (_, _) =>
        {
            completions.Add(host.Shell.Replace.OutputLayout.Current);
        };

        await inspection;
        await host.SettleAsync();

        OutputLayoutPublication completed = Assert.Single(completions);
        Assert.Same(completed.Panel, host.Model);
        Assert.Equal(0, host.Model.ErrorCount);
        Assert.Equal(0, host.Model.WarningCount);
        OutputLayoutNotice notice = Assert.IsType<OutputLayoutNotice>(host.Model.Notice);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, notice.Kind);
        Assert.NotEmpty(notice.Reason);
        Assert.Equal(Assert.Single(completed.Rows).Detail, notice.Reason);
        Assert.True(Assert.Single(host.Shell.Replace.GeneralReplaceMappings).CanSelectFile);
        Assert.NotNull(host.Shell.Replace.ReplaceBaseSlot.CurrentInspectionProjection);
        Assert.False(host.Shell.Replace.CanBuildReplace);
    }
}
