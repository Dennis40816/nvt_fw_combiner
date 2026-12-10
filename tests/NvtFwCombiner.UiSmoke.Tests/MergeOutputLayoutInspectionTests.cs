// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Inspection completion publishes current input diagnostics to the production Merge panel.</summary>
public sealed class MergeOutputLayoutInspectionTests
{
    /// <summary>Either input can fail first, retain planned facts, and show only the shared count in the layout.</summary>
    [AvaloniaTheory]
    [InlineData(CompositionSlotIds.MergeTp, false)]
    [InlineData(CompositionSlotIds.MergeTp, true)]
    [InlineData(CompositionSlotIds.MergeDp, false)]
    [InlineData(CompositionSlotIds.MergeDp, true)]
    public async Task SingleInvalidInputPublishesItsErrorAndReasonOnce(string slotId, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("merge-layout-single-invalid-input");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        host.Render();
        Assert.All(host.Shell.Merge.MergeSlots, static slot => Assert.False(slot.HasFile));
        Assert.Equal(0, host.Model.ErrorCount);
        Task inspection = host.Shell.WorkflowSession.SetSlotFileAsync(slotId,
            workspace.Write("one-byte.bin", [0]), TestContext.Current.CancellationToken);
        FirmwareSlotViewModel selected = Assert.Single(host.Shell.Merge.MergeSlots, static slot => slot.HasFile);
        Assert.Equal(slotId, selected.SlotId);
        Assert.True(selected.IsInputInspectionPending);
        OutputLayoutPublication pending = host.Shell.Merge.OutputLayout.Current;
        List<OutputLayoutPublication> completions = [];
        // Observe after synchronous selection/pending publication, before the asynchronous inspection completes.
        host.Shell.Merge.OutputLayout.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            completions.Add(host.Shell.Merge.OutputLayout.Current);
        };

        await inspection;
        await host.SettleAsync();

        Assert.True(selected.IsInputInspectionBlocking);
        Assert.True(selected.IsSemanticStateError);
        Assert.False(selected.IsInputInspectionPending);
        OutputLayoutPublication completed = Assert.Single(completions);
        Assert.NotSame(pending, completed);
        Assert.Same(completed.Panel, host.Model);
        Assert.Equal(1, host.Model.ErrorCount);
        Assert.Null(host.Model.Notice);
        Assert.Equal(completed.CoverageSegments, host.Model.Segments);
        Assert.Equal(completed.CoverageRows, host.Model.CoverageRows);
        Assert.NotEmpty(completed.Rows);
        Assert.NotEmpty(host.Model.Rows);
        Assert.Equal(pending.CoverageSegments.Select(static segment => (segment.RangeStart, segment.RangeEndExclusive)),
            completed.CoverageSegments.Select(static segment => (segment.RangeStart, segment.RangeEndExclusive)));
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsVisible);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
        Assert.False(host.Panel.FindControl<TextBlock>("LayoutScaleUnavailable")!.IsVisible);
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        // Issues lists this error, so the layout does not carry its reason.
        Assert.Empty(host.Model.InputErrors);
        string reason = selected.SemanticStateText;
        IssueCardViewModel issue = Assert.IsType<IssueCardViewModel>(selected.IssueCard);
        Assert.NotEmpty(issue.Summary);
        Assert.Contains(issue.Summary, reason, StringComparison.Ordinal);
        Assert.NotEmpty(reason);
        // The issue list carries this error, so the layout does not write it a second time.
        Assert.NotNull(host.Shell.Merge.Issues.Projection.SlotKey(selected.InspectedSlotId!));
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.IsEffectivelyVisible);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == reason);
        TextBlock issues = host.Panel.FindControl<TextBlock>("LayoutIssues")!;
        Assert.True(issues.IsEffectivelyVisible);
        Assert.Equal(chinese ? "有 1 個輸入問題阻擋 Build" : "Blocked by 1 input issue", issues.Text);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.All(host.Shell.Merge.MergeSlots.Where(slot => slot.SlotId != slotId), static slot => Assert.False(slot.HasFile));

        host.Shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        host.Render();
        Assert.Empty(host.Model.InputErrors);
        string translated = selected.SemanticStateText;
        Assert.NotEqual(reason, translated);
        // Switching language keeps the error on the list only, and drops the old text.
        Assert.NotNull(host.Shell.Merge.Issues.Projection.SlotKey(selected.InspectedSlotId!));
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && (block.Text == translated || block.Text == reason));
        Assert.Equal(1, host.Model.ErrorCount);
        Assert.Equal(chinese ? "Blocked by 1 input issue" : "有 1 個輸入問題阻擋 Build", issues.Text);

        foreach (bool useChinese in new[] { false, true, false })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            Assert.Equal(1, host.Shell.Merge.Issues.Projection.Model!.ErrorCount);
            Assert.Equal(IssueListSeverity.Error, Assert.Single(host.Shell.Merge.Issues.Projection.Model!.Issues).Severity);
            Assert.Equal(1, host.Model.ErrorCount);
            Assert.Equal(useChinese ? "有 1 個輸入問題阻擋 Build" : "Blocked by 1 input issue", issues.Text);
            Assert.Equal(issues.Text, host.Shell.Merge.MergeReadinessStatus);
            await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, selected, selected.IssueCard!.Summary, host.Render);
        }

        await host.Shell.WorkflowSession.ClearSlotFileAsync(slotId, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Equal(0, host.Model.ErrorCount);
        Assert.Empty(host.Model.InputErrors);
        Assert.Empty(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.Children);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.IsVisible);
    }
}
