// Copyright (c) 2026. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>General Merge empty-row and publication acceptance scenarios.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>GM4-02: a fileless row with overlapping authored ranges contributes no operation or bytes.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeFilelessRowWithRangesIsOmittedFromBuild()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel selected = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        selected.TargetStartAddress = "0x2";
        host.Shell.Merge.GeneralMergeOutputLength = "0x8";
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel empty = host.Shell.Merge.GeneralMergeMappings[^1];
        empty.SourceStartAddress = "0x1";
        empty.TargetStartAddress = "0x2";
        empty.Length = "0x4";
        await host.SettleAsync();

        Assert.False(empty.HasFile);
        Assert.Null(empty.AcceptedFileStamp);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        GeneralMappingDraftRow row = Assert.Single(draft.Mappings.Rows);
        Assert.Equal(selected.MappingId, row.MappingId);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, row.TargetAddressSpaceId);
        Assert.Equal(new ByteRange(2, 4), row.TargetRange);
        Assert.Equal(selected.MappingId, Assert.Single(host.Shell.Merge.CurrentIssueSession.Slots).DefinitionId);
        _ = Assert.Single(host.Shell.Merge.GeneralMergeAdmission!.OccupancySegments);
        string output = workspace.PathFor("output.bin");

        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(output);

        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        using BinaryReader reader = new(File.OpenRead(output));
        Assert.Equal([0xFF, 0xFF, 0x10, 0x11, 0x12, 0x13, 0xFF, 0xFF], reader.ReadBytes(16));
        Assert.Empty(host.Shell.Reports.LoadedReport.Issues);
    }

    /// <summary>GM4-40: closing or navigating away rejects an already prepared General delivery.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergeWindowCloseOrNavigationRevokesPreparedDelivery(bool closeWindow)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(host.Shell.OutputDelivery.IsOpen);

        if (closeWindow)
        {
            await ReportControlTestHost.CloseAndFlushAsync(host.Window);
            Assert.Equal(WindowClosePhase.Closed, host.Window.ClosePhase);
        }
        else
        {
            host.Shell.ShowHomeCommand.Execute(null);
            Assert.True(host.Shell.Navigation.IsNavigationClearConfirmationOpen);
            host.Shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            Assert.Equal(ShellPage.Home, host.Shell.SelectedPage);
        }
        string output = workspace.PathFor("revoked.bin");

        await host.Shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(output)));

        Assert.False(File.Exists(output));
        Assert.False(host.Shell.RunSession.IsRunInProgress);
        Assert.False(host.Shell.BuildResult.HasLatestCommittedOutput);
    }
}
