// Copyright (c) 2026. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises accepted General workflow inputs and output ownership.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>A context round trip drops rejected-edit diagnosis until a new preparation succeeds.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge, "NT51926")]
    [InlineData(ExperienceIds.GeneralMerge, "NT51927")]
    public async Task GeneralMergeContextRoundTripDropsRetainedCoverage(string mode, string ic)
    {
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(ic);
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-context-round-trip");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        PresentationHostServices services = PresentationTestHost.CreateServices(
            ApplicationVersionProvider.InformationalVersion, host, static inner => inner);
        MainWindowViewModel shell = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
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
        MemoryCoverageSegmentViewModel[] coverage = [.. shell.Merge.OutputLayout.Current.CoverageSegments];

        mapping.Length = "invalid";
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(shell.Merge.CanBuildMerge);
        Assert.Equal(
            coverage.Select(segment => (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)),
            shell.Merge.OutputLayout.Current.CoverageSegments.Select(segment =>
                (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)));
        shell.Merge.SelectedMergeMode = mode;
        shell.WorkflowSession.SelectedIc = ic;
        Assert.Equal(mode, shell.Merge.SelectedMergeMode);
        Assert.Equal(ic, shell.WorkflowSession.SelectedIc);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(source, mapping.FilePath);
        Assert.Equal("invalid", mapping.Length);
        Assert.False(shell.Merge.CanBuildMerge);
        Assert.False(shell.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.Equal("Waiting for source mapping",
            Assert.Single(shell.Merge.OutputLayout.Current.CoverageSegments).SourceLabel);
        mapping.Length = "2";
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        Assert.Equal(
            coverage.Select(segment => (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)),
            shell.Merge.OutputLayout.Current.CoverageSegments.Select(segment =>
                (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)));
    }

    /// <summary>Rejected edits preserve diagnostic coverage while revoking pending and open output confirmation.</summary>
    [AvaloniaTheory]
    [InlineData("source-syntax", false)]
    [InlineData("source-syntax", true)]
    [InlineData("target-syntax", false)]
    [InlineData("target-syntax", true)]
    [InlineData("length-syntax", false)]
    [InlineData("length-syntax", true)]
    [InlineData("zero-length", false)]
    [InlineData("zero-length", true)]
    [InlineData("source-bounds", false)]
    [InlineData("source-bounds", true)]
    [InlineData("target-bounds", false)]
    [InlineData("target-bounds", true)]
    [InlineData("output-length", false)]
    [InlineData("output-length", true)]
    [InlineData("output-fill", false)]
    [InlineData("output-fill", true)]
    public async Task GeneralMergeRejectedEditPreservesCoverageAndRejectsOutput(string change, bool confirmationOpen)
    {
        ArgumentNullException.ThrowIfNull(change);
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-rejected-edit");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        ShellNavigationSystemTests.HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        PresentationHostServices services = PresentationTestHost.CreateServices(
            ApplicationVersionProvider.InformationalVersion, host, static inner => inner, outputNaming: naming);
        MainWindowViewModel shell = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.Length = "2";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [1, 2]), TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        MemoryCoverageSegmentViewModel[] coverage = [.. shell.Merge.OutputLayout.Current.CoverageSegments];
        Task preparing = shell.Merge.RequestBuildOutputDeliveryAsync();
        _ = await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            if (confirmationOpen)
            {
                naming.Release.SetResult();
                await preparing.WaitAsync(TestContext.Current.CancellationToken);
                Assert.True(shell.OutputDelivery.IsOpen);
            }

            switch (change)
            {
                case "source-syntax":
                    mapping.SourceStartAddress = "invalid";
                    break;
                case "target-syntax":
                    mapping.TargetStartAddress = "invalid";
                    break;
                case "length-syntax":
                    mapping.Length = "invalid";
                    break;
                case "zero-length":
                    mapping.Length = "0";
                    break;
                case "source-bounds":
                    mapping.SourceStartAddress = "1";
                    break;
                case "target-bounds":
                    mapping.TargetStartAddress = "0x10";
                    break;
                case "output-length":
                    shell.Merge.GeneralMergeOutputLength = "invalid";
                    break;
                case "output-fill":
                    shell.Merge.GeneralMergeOutputFillByte = "invalid";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(change));
            }
            await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(shell.Merge.CanBuildMerge);
            Assert.False(shell.Merge.PreviewMergeCommand.CanExecute(null));
            Assert.Equal(
                coverage.Select(segment => (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)),
                shell.Merge.OutputLayout.Current.CoverageSegments.Select(segment =>
                    (segment.RangeLabel, segment.SourceLabel, segment.Detail, segment.FillRole)));
            _ = naming.Release.TrySetResult();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
            string output = workspace.PathFor("stale.bin");
            await shell.OutputDelivery.ConfirmLooseAsync(output, null, false, false);
            Assert.False(File.Exists(output));
            Assert.Equal(confirmationOpen, shell.OutputDelivery.IsOpen);
            if (confirmationOpen)
            {
                Assert.False(shell.OutputDelivery.CanConfirm);
                Assert.Equal(shell.Text.OutputDeliveryStaleAcceptedSession, shell.OutputDelivery.ValidationMessage);
                shell.OutputDelivery.CancelCommand.Execute(null);
            }
            Assert.False(shell.OutputDelivery.IsOpen);

            mapping.SourceStartAddress = "0";
            mapping.TargetStartAddress = "0";
            mapping.Length = "2";
            shell.Merge.GeneralMergeOutputLength = "0x10";
            shell.Merge.GeneralMergeOutputFillByte = "0x00";
            await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
            shell.WorkflowSession.ClearSelectedInputs(ShellPage.Merge);
            Assert.False(shell.Merge.CanBuildMerge);
            Assert.Equal("Waiting for source mapping",
                Assert.Single(shell.Merge.OutputLayout.Current.CoverageSegments).SourceLabel);
        }
        finally
        {
            _ = naming.Release.TrySetResult();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
        }
    }
}
