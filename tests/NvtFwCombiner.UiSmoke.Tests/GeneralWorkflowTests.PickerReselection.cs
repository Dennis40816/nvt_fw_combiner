// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    /// <summary>General path-only reselection reaches the exact-instance refusal rather than a pending stamp.</summary>
    [Fact]
    public async Task GeneralMergePathOnlyReselectionExposesExactInstanceRefusal()
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-picker-exact-instance");
        string firstPath = workspace.Write("first.bin", [0x10, 0x11, 0x12, 0x13]);
        string secondPath = workspace.Write("second.bin", [0x30, 0x31, 0x32, 0x33]);
        GeneralMappingDraftRow row = new("mapping-1", ExplicitMappingOperationKind.CopyRange,
            GeneralMappingSource.File(firstPath), new ByteRange(0, 4),
            CompositionAddressSpaceIds.OutputImage, new ByteRange(0x7000, 4),
            OverlapPolicy.Reject, 1, "Selected source identity regression.");
        GeneralMergeDraftState firstDraft = new(new GeneralMergeOutputInitializer(0x40000, 0xFF),
            new GeneralMappingDraftState([row]));
        GeneralMergeDraftState secondDraft = new(firstDraft.OutputInitializer,
            new GeneralMappingDraftState([row.RebindSelectedFile(secondPath)]));
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation first = await TestHost.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51929", firstDraft, TestContext.Current.CancellationToken);
        Assert.True(first.Succeeded, string.Join("; ", first.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(first.AcceptedSession);

        GeneralAuthoringSessionPreparation second = await TestHost.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51929", secondDraft, TestContext.Current.CancellationToken);
        AuthoringSessionState freshSession = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation fresh = await TestHost.GeneralAuthoring.PrepareMergeSessionAsync(
            freshSession, "NT51929", secondDraft, TestContext.Current.CancellationToken);

        Assert.Null(second.AcceptedSession);
        CompositionIssue issue = Assert.Single(second.Issues);
        Assert.Equal(CapabilityCatalogIssueCodes.RouteUnavailable, issue.Code);
        Assert.Equal("The selected General Merge route is unavailable.", issue.Message);
        Assert.True(fresh.Succeeded, string.Join("; ", fresh.Issues));
        ResolvedCapability original = Assert.IsType<ResolvedCapability>(accepted.ExactCapability);
        ResolvedCapability replacement = Assert.IsType<ResolvedCapability>(fresh.AcceptedSession?.ExactCapability);
        Assert.Equal(original.ResolutionToken, replacement.ResolutionToken);
        Assert.Equal(original.CapabilityFingerprint, replacement.CapabilityFingerprint);
        Assert.Equal(original.CompiledComposition.CompilationFingerprint,
            replacement.CompiledComposition.CompilationFingerprint);
        Assert.NotSame(original.CompiledComposition, replacement.CompiledComposition);
        AuthoringSessionTransitionResult activation = session.Activate(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(replacement,
                new Dictionary<string, long>(StringComparer.Ordinal) { [row.MappingId] = 4 }));
        Assert.False(activation.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.InvalidPublication, activation.Issue?.Code);
        Assert.Equal("Matching fingerprints cannot replace the retained exact compilation instance.",
            activation.Issue?.Message);
        Assert.Same(accepted, session.CurrentSnapshot);
    }

    /// <summary>Standard Merge also rejects an older picker after accepting a newer source path.</summary>
    [AvaloniaFact]
    public async Task StandardMergeNewerPickerKeepsAcceptedSourceWhenOlderReturnsLast()
    {
        using TempWorkspace workspace = TempWorkspace.Create("standard-picker-reselection");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        FirmwareSlotViewModel slot = Assert.Single(host.Shell.Merge.MergeSlots,
            static slot => slot.SlotId == CompositionSlotIds.MergeDp);
        string originalPath = Assert.IsType<string>(slot.FilePath);
        byte[] bytes = File.ReadAllBytes(originalPath);
        string newerPath = workspace.Write("newer.bin", bytes);
        WorkflowPickerSelectionLease older = Assert.IsType<WorkflowPickerSelectionLease>(
            host.Shell.WorkflowSession.BeginFirmwarePickerSelection(slot.SlotId, slot));
        WorkflowPickerSelectionLease newer = Assert.IsType<WorkflowPickerSelectionLease>(
            host.Shell.WorkflowSession.BeginFirmwarePickerSelection(slot.SlotId, slot));

        await host.Shell.WorkflowSession.SetSlotFileFromPickerAsync(
            newer, newerPath, TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.Equal(newerPath, slot.FilePath);
        Assert.Equal(FileStamp.FromBytes(bytes), slot.CurrentInspectionProjection?.InputSlotStatus?.FileStamp);
        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, host.Shell.Merge.Inspection.State);
        Task acceptedPreparation = host.Shell.Merge.Inspection.ActiveTask;
        AuthoringRevision acceptedRevision = host.Shell.Merge.StandardMergeAuthoringRevision;
        await host.Shell.WorkflowSession.SetSlotFileFromPickerAsync(
            older, originalPath, TestContext.Current.CancellationToken);

        Assert.Same(acceptedPreparation, host.Shell.Merge.Inspection.ActiveTask);
        Assert.Equal(acceptedRevision, host.Shell.Merge.StandardMergeAuthoringRevision);
        Assert.Equal(newerPath, slot.FilePath);
        Assert.Equal(FileStamp.FromBytes(bytes), slot.CurrentInspectionProjection?.InputSlotStatus?.FileStamp);
    }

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
        await host.Shell.Merge.BuildMergeAsync(outputPath);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        byte[] expected = [.. Enumerable.Repeat((byte)0xFF, 0x40000)];
        newerBytes.CopyTo(expected, 0x7000);
        Assert.Equal(expected, File.ReadAllBytes(outputPath));
    }
}
