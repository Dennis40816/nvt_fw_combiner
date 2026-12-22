// Copyright (c) 2026. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises workflow navigation and canonical catalog reconciliation.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Catalog withdrawal republishes pending coverage after a rejected General Merge edit.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CatalogWithdrawalDropsRejectedGeneralMergeCoverage(bool retainReplaceRoutes)
    {
        using TempWorkspace workspace = TempWorkspace.Create("catalog-withdrawal-coverage");
        MutableAbCatalogPolicy policy = new();
        (_, MainWindowViewModel shell) = CreateCatalogRefreshViewModel(policy);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.Length = "2";
        string source = workspace.Write("source.bin", [1, 2]);
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, source,
            TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        OutputLayoutPublication accepted = shell.Merge.OutputLayout.Current;
        Assert.NotNull(accepted.Layout);
        Assert.NotNull(accepted.Panel);

        mapping.Length = "invalid";
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(shell.Merge.CanBuildMerge);
        Assert.Equal(
            accepted.CoverageSegments.Select(segment =>
                (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)),
            shell.Merge.OutputLayout.Current.CoverageSegments.Select(segment =>
                (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)));

        if (retainReplaceRoutes)
        {
            policy.DisableEveryWorkflow(ExperienceIds.StandardMerge);
            policy.DisableEveryWorkflow(ExperienceIds.AbMerge);
            policy.DisableEveryWorkflow(ExperienceIds.GeneralMerge);
        }
        else
        {
            policy.DisableEveryRoute();
        }
        await shell.MessageCenter.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(retainReplaceRoutes, shell.WorkflowSession.HasWorkflowAuthoringChoices);
        Assert.Empty(shell.WorkflowSession.IcChoices);
        Assert.Equal(string.Empty, shell.WorkflowSession.SelectedIc);
        Assert.Equal(source, mapping.FilePath);
        Assert.Equal("invalid", mapping.Length);
        Assert.False(shell.Merge.CanBuildMerge);
        Assert.False(shell.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.NotSame(accepted.Panel, shell.Merge.OutputLayout.Current.Panel);
        Assert.Null(shell.Merge.OutputLayout.Current.Layout);
        Assert.Null(shell.Merge.OutputLayout.Current.Revision);
        Assert.NotNull(shell.Merge.OutputLayout.Current.Panel);
        Assert.NotNull(shell.Merge.OutputLayout.Current.Panel.Notice);
    }
}
