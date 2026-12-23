// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>One blocked cause per input retains both topology locations in the final consumer snapshot.</summary>
    [Fact]
    public async Task PrecompileTopologySnapshotCorrelatesBlockedSlotsAndRetainsLocations()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-topology-snapshot");
        FirmwareInspectionBatchResult batch = await InspectPrecompileInputsAsync(workspace, CreateTp(0x97, 1), CreateTp(0x97, 2));
        AuthoringInputSlotStatus[] statuses = [.. batch.InspectionsById.Values.Select(static input => input.InputSlotStatus!)];
        AuthoringInputSlotStatus first = statuses[0];
        ActiveSessionSnapshot session = new(first.WorkflowId, first.ResolutionToken, first.AuthoringRevision,
            first.RouteId, first.CapabilityFingerprint, false, "NT51950", "single", "", ["NT51950"], ["single"],
            [], null, null, [], inputSlotStatuses: statuses);
        CompositionIssueSnapshotIdentity identity = new(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring);
        CapabilityActionAvailability availability = CapabilityActionReadinessResolver.ResolveBuildAvailability(session, session.WorkflowId);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, availability), statuses);

        int errorCount = snapshot.Occurrences.Count(static occurrence => occurrence.Severity == CompositionIssueSeverity.Error);
        TestContext.Current.TestOutputHelper?.WriteLine($"Error occurrences: {errorCount}; readiness blockers: {availability.Blockers.Count}");
        Assert.False(availability.IsAvailable);
        Assert.Equal(3, availability.Blockers.Count);
        Assert.Equal(3, errorCount);
        Assert.Equal(3, snapshot.Occurrences.Count);
        CompositionIssueOccurrence[] topology = [.. snapshot.Occurrences.Where(static occurrence =>
            occurrence.OccurrenceId.Cause.Code == "AB_TP_TOPOLOGY_MISMATCH")];
        Assert.Equal(["tp-a-input", "tp-b-input"], topology.Select(static occurrence => occurrence.OccurrenceId.Cause.SubjectId));
        Assert.All(topology, static occurrence =>
        {
            CompositionIssueLocation location = Assert.Single(occurrence.Locations);
            Assert.Equal(occurrence.OccurrenceId.Cause.SubjectId, location.AddressSpaceId);
            Assert.Equal(location.AddressSpaceId, location.SlotId);
            Assert.Equal(new ByteRange(0x36017, 1), location.SourceRange);
            Assert.Equal(2, occurrence.References.Count);
            _ = Assert.Single(occurrence.Details, static detail => detail is CompositionIssueInputDetail);
            _ = Assert.Single(occurrence.Details, static detail => detail is CompositionIssueBlockerDetail);
        });
        Assert.Empty(snapshot.PendingReasons);
    }

    private static async Task<FirmwareInspectionBatchResult> InspectPrecompileInputsAsync(TempWorkspace workspace, byte[] a, byte[] b)
    {
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        string pathA = workspace.Write("a.bin", a);
        string pathB = workspace.Write("b.bin", b);
        string pathDp = workspace.Write("dp.bin", new byte[0x80000]);
        return await host.FirmwareInspectionExperience.InspectFirmwareBatchAsync("NT51950", FirmwareInspectionWorkflow.AbMerge,
            [new("a", pathA, AddressSpaceId: "tp-a-input", AbMergeTopologyToken: "single"),
                new("b", pathB, AddressSpaceId: "tp-b-input", AbMergeTopologyToken: "single"),
                new("dp", pathDp, AddressSpaceId: "dp-ab-input", AbMergeTopologyToken: "single")],
            TestContext.Current.CancellationToken);
    }
}
