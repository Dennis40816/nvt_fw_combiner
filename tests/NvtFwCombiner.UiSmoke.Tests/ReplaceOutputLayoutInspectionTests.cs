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
    /// <summary>A sole invalid Reference publishes one completion with its error count and complete blocked reason.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SingleInvalidReferencePublishesItsErrorAndBlockedNoticeOnce(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-single-invalid-reference");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        host.Render();
        Assert.All(host.Shell.Replace.ReplaceSlots, static slot => Assert.False(slot.HasFile));
        Assert.Equal(0, host.Model.ErrorCount);
        Task inspection = host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("one-byte-reference.bin", [0]), TestContext.Current.CancellationToken);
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
}
