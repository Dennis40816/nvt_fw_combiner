// Copyright (c) 2026. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>General Merge picker completion order and accepted-source delivery coverage.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>A newer General selection remains accepted when an older picker returns last.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeNewerPickerKeepsAcceptedSourceWhenOlderReturnsLast()
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-picker-reselection");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        Assert.True(mapping.AcceptedFileStamp == FileStamp.FromBytes([0x10, 0x11, 0x12, 0x13]),
            $"Initial: {host.Shell.Merge.Inspection.State}; {mapping.InspectionIssue}; " +
            $"{mapping.IssueMessage}; {host.Shell.Merge.Inspection.Loading.Detail}; {host.Shell.Merge.MergeReadinessStatus}");
        ActiveSessionSnapshot? initialSession = host.Shell.Merge.CaptureRunContext(ExperienceIds.GeneralMerge).AcceptedSession;
        WorkflowPickerSelectionLease older = Assert.IsType<WorkflowPickerSelectionLease>(
            host.Shell.WorkflowSession.BeginFirmwarePickerSelection(mapping.MappingId, mapping));
        WorkflowPickerSelectionLease newer = Assert.IsType<WorkflowPickerSelectionLease>(
            host.Shell.WorkflowSession.BeginFirmwarePickerSelection(mapping.MappingId, mapping));
        byte[] newerBytes = [0x30, 0x31, 0x32, 0x33];
        string newerPath = workspace.Write("newer.bin", newerBytes);

        await host.Shell.WorkflowSession.SetSlotFileFromPickerAsync(
            newer, newerPath, TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.Equal(newerPath, mapping.FilePath);
        Assert.True(mapping.AcceptedFileStamp == FileStamp.FromBytes(newerBytes),
            $"Newer: {host.Shell.Merge.Inspection.State}; {mapping.InspectionIssue}; " +
            $"{mapping.IssueMessage}; {host.Shell.Merge.Inspection.Loading.Detail}; {host.Shell.Merge.MergeReadinessStatus}; " +
            $"CanBuild={host.Shell.Merge.CanBuildMerge}; " +
            $"RetainedPreviousSession={ReferenceEquals(initialSession, host.Shell.Merge.CaptureRunContext(ExperienceIds.GeneralMerge).AcceptedSession)}");
        Assert.Null(mapping.InspectionIssue);
        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, host.Shell.Merge.Inspection.State);
        Task acceptedPreparation = host.Shell.Merge.Inspection.ActiveTask;

        await host.Shell.WorkflowSession.SetSlotFileFromPickerAsync(
            older, workspace.Write("older.bin", [0x20, 0x21, 0x22, 0x23]),
            TestContext.Current.CancellationToken);

        Assert.Same(acceptedPreparation, host.Shell.Merge.Inspection.ActiveTask);
        Assert.Equal(newerPath, mapping.FilePath);
        Assert.Equal(FileStamp.FromBytes(newerBytes), mapping.AcceptedFileStamp);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        string outputPath = workspace.PathFor("output.bin");
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(outputPath);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        byte[] expected = [.. Enumerable.Repeat((byte)0xFF, 0x40000)];
        newerBytes.CopyTo(expected, 0x7000);
        Assert.Equal(expected, File.ReadAllBytes(outputPath));
    }
}
