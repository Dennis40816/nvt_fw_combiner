// Copyright (c) 2026. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exact General Merge preparation-failure and selected-file diagnosis scenarios.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>GM4-07: a deterministic missing input leaves its typed failure visible on the selected row.</summary>
    [AvaloniaFact]
    public async Task GeneralMergePreparationFailureShowsSelectedRowIssue()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);

        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.PathFor("missing.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.Null(mapping.AcceptedFileStamp);
        Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, mapping.InspectionIssue!.Code);
        Assert.Equal(WorkflowInspectionAttemptState.Failed, host.Shell.Merge.Inspection.State);
        Assert.True(host.Shell.Merge.Inspection.Loading.IsVisible);
        Assert.True(host.Shell.Merge.Inspection.Loading.CanRetry);
        Assert.Equal(mapping.InspectionIssue.Code, host.Shell.Merge.Inspection.Loading.HiddenDetail);
        Assert.Equal(mapping.MappingId, mapping.InspectionIssue.DefinitionId);
        Assert.True(mapping.HasIssue);
        Assert.Equal($"This file could not be read.\nFile: {mapping.DisplayName}\nCheck read access and select the file again.", mapping.IssueMessage);
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => card.IsEffectivelyVisible && ReferenceEquals(card.DataContext, mapping));
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == mapping.IssueMessage);
    }

    /// <summary>GM4-11: both unreadable selections retain visible filenames and row-specific diagnoses.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeUnreadableInputsShowBothFileNamesAndIssues()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel first = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        await host.Shell.WorkflowSession.SetSlotFileAsync(first.MappingId,
            workspace.PathFor("missing-first.bin"), TestContext.Current.CancellationToken);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[^1];
        second.TargetStartAddress = "0x8000";
        second.Length = "4";

        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.PathFor("missing-second.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.Equal(["missing-first.bin", "missing-second.bin"],
            host.Shell.Merge.GeneralMergeMappings.Select(static mapping => mapping.DisplayName));
        Assert.All(host.Shell.Merge.GeneralMergeMappings, mapping =>
        {
            Assert.Null(mapping.AcceptedFileStamp);
            Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, mapping.InspectionIssue!.Code);
            Assert.Equal(mapping.MappingId, mapping.InspectionIssue.DefinitionId);
            Assert.Equal($"This file could not be read.\nFile: {mapping.DisplayName}\nCheck read access and select the file again.", mapping.IssueMessage);
            FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
                card => card.IsEffectivelyVisible && ReferenceEquals(card.DataContext, mapping));
            Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == mapping.DisplayName);
            Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == mapping.IssueMessage);
        });
    }
}
