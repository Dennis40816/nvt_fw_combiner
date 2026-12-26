// Copyright (c) 2026. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises rejected General edits without replacing their visible diagnosis.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>Syntax and admission rejection preserve the trunk notice, coverage and empty issue list.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task GeneralMergeRejectedEditKeepsVisibleDiagnosis(bool rejectedAdmission, bool preparedBefore)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-rejected-visibility");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Shell.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        mapping.Length = "2";
        string source = workspace.Write("source.bin", [1, 2]);
        if (preparedBefore)
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, source,
                TestContext.Current.CancellationToken);
            await host.SettleAsync();
            Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        }
        MemoryCoverageSegmentViewModel[] coverage = [.. host.Shell.Merge.OutputLayout.Current.CoverageSegments];

        mapping.TargetStartAddress = rejectedAdmission ? "0x10" : "0x";
        if (!preparedBefore)
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, source,
                TestContext.Current.CancellationToken);
        }
        await host.SettleAsync();

        Assert.Equal(
            coverage.Select(static segment => (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)),
            host.Shell.Merge.OutputLayout.Current.CoverageSegments.Select(static segment =>
                (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)));
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.Merge.BuildMergeCommand.CanExecute(null));
        Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.Empty(host.Shell.Merge.Issues.Projection.Model?.Issues ?? []);
        Assert.Equal(preparedBefore, host.Shell.Merge.CurrentIssueSession is not null);
        if (preparedBefore)
        {
            Assert.Empty(host.Shell.Merge.BuildAvailability.Blockers);
        }
        if (rejectedAdmission)
        {
            GeneralAuthoringAdmissionIssue issue = Assert.Single(host.Shell.Merge.GeneralMergeAdmission!.Issues);
            Assert.Equal(GeneralAuthoringIssueCodes.TargetOutOfBounds, issue.Code);
            Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
            Assert.Equal(
                string.Join(Environment.NewLine, host.Shell.Text.Get("MappingTargetOutOfBounds"),
                    $"Source 1 · source.bin · {host.Shell.Text.Get("OutputLabel")} [0x10, 0x12)", host.Shell.Text.Get("MappingTargetOutOfBoundsAction")),
                host.Model.Notice.Reason);
            Assert.Equal(host.Shell.Text.Format("GeneralMergeBlocked", 1), host.Shell.Merge.MergeReadinessStatus);
        }
        else if (preparedBefore)
        {
            Assert.Equal(host.Shell.Text.Format("RuleRangesIncomplete", "Source 1"), host.Shell.Merge.RuleSaveHint);
            Assert.Null(host.Model.Notice);
        }
        else
        {
            Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice!.Kind);
            Assert.Equal("Waiting for source mapping", Assert.Single(coverage).SourceLabel);
            Assert.False(string.IsNullOrWhiteSpace(host.Model.Notice.Reason));
        }
    }

    /// <summary>A genuinely incomplete hex edit or rejected admission cannot deliver an earlier preparation.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergeRejectedEditRefusesEarlierDelivery(bool rejectedAdmission)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-rejected-delivery");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(host.Shell.OutputDelivery.IsOpen);

        Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = rejectedAdmission ? "0x50000" : "0x";
        await host.SettleAsync();
        string output = workspace.PathFor("stale.bin");
        await host.Shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(output)));

        Assert.False(File.Exists(output));
        Assert.True(host.Shell.OutputDelivery.IsOpen);
        Assert.False(host.Shell.OutputDelivery.CanConfirm);
        Assert.Equal(host.Shell.Text.OutputDeliveryStaleAcceptedSession, host.Shell.OutputDelivery.ValidationMessage);
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
    }
}
