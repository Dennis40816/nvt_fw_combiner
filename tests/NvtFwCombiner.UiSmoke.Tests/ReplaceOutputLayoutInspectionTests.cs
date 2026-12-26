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
    /// <summary>A sole invalid Reference publishes its reason in Issues and one shared blocked count.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SingleInvalidReferencePublishesItsIssueAndSharedCountOnce(bool chinese)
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
        IssueListModel model = Assert.IsType<IssueListModel>(host.Shell.Replace.Issues.Projection.Model);
        IssueListItem issue = Assert.Single(model.Issues);
        Assert.Equal(IssueListSeverity.Error, issue.Severity);
        Assert.Equal("input.reference.unrecognized", Assert.Single(issue.DetailLines));
        Assert.Equal(chinese ? $"{reference.Title} 未通過檢查" : $"{reference.Title} failed inspection", issue.Sentence);
        Assert.Equal(chinese ? "請選擇相容的 BIN。" : "Select a compatible BIN.", issue.Message!.Action);
        Assert.Equal(1, model.ErrorCount);
        Assert.Null(host.Model.Notice);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsVisible);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == issue.Sentence);
        TextBlock issues = host.Panel.FindControl<TextBlock>("LayoutIssues")!;
        Assert.True(issues.IsEffectivelyVisible);
        Assert.Equal(chinese ? "有 1 個輸入問題阻擋 Build" : "Blocked by 1 input issue", issues.Text);
        Assert.Equal(string.Join(Environment.NewLine, issues.Text, host.Shell.Text.FileFact("one-byte-reference.bin"), host.Shell.Text.Get("MemoryReviewIssues")),
            host.Shell.Replace.ReplaceReadinessStatus);
        Assert.False(host.Panel.FindControl<NvtFwCombiner.Presentation.Avalonia.Views.OutputLayoutRowList>("LayoutTree")!.IsVisible);
        Assert.False(host.Shell.Replace.CanBuildReplace);
        Assert.All(host.Shell.Replace.ReplaceSlots.Where(slot => slot.SlotId != CompositionSlotIds.ReplaceBase),
            static slot => Assert.False(slot.HasFile));
    }
}
