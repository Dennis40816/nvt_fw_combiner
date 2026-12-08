// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises complete public firmware batches with original runtime inputs and synthetic invalid metadata.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Every formal witness sends all original files through both public inspection hosts.</summary>
        [Theory]
        [MemberData(nameof(MetadataNamingFormalRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task MetadataBatchFormalPublicHostsMatchV2Async(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("metadata-batch-formal");
            (CompositionHostServices v2, CompositionHostServices current) = await Comparison.MetadataBatchHostsAsync();
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                item => item.RouteId == routeId);

            await Comparison.InspectMetadataNamingWitnessesAsync(fixture, workspace, v2, current);
        }
    }

    private async Task InspectMetadataNamingWitnessesAsync(CanonicalFormalRouteRuntimeFixture fixture,
        TempWorkspace workspace, CompositionHostServices v2, CompositionHostServices current)
    {
        foreach (CanonicalFormalRouteRuntimeCase witness in CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2))
        {
            CapabilityRouteIdentity identity = fixture.Policy.Identity;
            Dictionary<string, string> paths = MetadataNamingPaths(witness);
            string? selection = MetadataNamingSelection(v2, witness);
            ActiveSessionSnapshot expectedSession = await PrepareMetadataNamingSessionAsync(v2, identity.WorkflowId,
                identity.IcId, selection, paths);
            ActiveSessionSnapshot actualSession = await PrepareMetadataNamingSessionAsync(current, identity.WorkflowId,
                identity.IcId, MetadataNamingSelection(current, witness), paths);
            Assert.Equal(identity.RouteId, expectedSession.SelectedRouteId);
            Assert.Equal(identity.RouteId, actualSession.SelectedRouteId);
            FirmwareInspectionSnapshotInput[] inputs = MetadataBatchInputs(identity.WorkflowId, paths,
                expectedSession, selection);
            FirmwareInspectionSnapshotInput[] candidate = [.. inputs.Select(input =>
                input with { ExactCapability = actualSession.ExactCapability })];
            output.WriteLine($"{witness.CaseId} | original formal witness files; runtime parity only, not Golden");

            FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                identity.IcId, inputs, TestContext.Current.CancellationToken);
            FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                identity.IcId, candidate, TestContext.Current.CancellationToken);

            Assert.Contains(expected.InspectionsById.Values, static snapshot => snapshot.InputSlotStatus is { IsTerminal: true, BlocksBuild: false });
            Assert.Contains(expected.InspectionsById.Values, static snapshot =>
                snapshot.FirmwareConfig is { IsFirmwareVersionBarValid: true } ||
                snapshot.CtrlRamBaseInspection is { Kind: CtrlRamBaseKind.AbFlash });
            AssertMetadataBatchUsingExistingOwner(expected, actual, v2, current);
        }
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Missing fields, invalid complement and valid metadata use real public batches, never waiting-only pins.</summary>
        [Theory]
        [InlineData(ExperienceIds.CtrlRamReplace, "missing")]
        [InlineData(ExperienceIds.CtrlRamReplace, "malformed")]
        [InlineData(ExperienceIds.CtrlRamReplace, "valid")]
        [InlineData(ExperienceIds.AbMerge, "valid")]
        [InlineData(ExperienceIds.StandardMerge, "missing")]
        [InlineData(ExperienceIds.StandardMerge, "malformed")]
        [InlineData(ExperienceIds.StandardMerge, "valid")]
        public async Task MetadataBatchMetadataStatesPublicHostsMatchV2Async(string workflow, string state)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(state);
            using TempWorkspace workspace = TempWorkspace.Create("metadata-batch-states");
            _ = await Comparison.InspectMetadataStateAsync(workflow, state, workspace);
        }
    }

    private async Task<(FirmwareInspectionBatchResult Expected, FirmwareInspectionBatchResult Actual)>
        InspectMetadataStateAsync(string workflow, string state, TempWorkspace workspace)
    {
        string ic = workflow == ExperienceIds.CtrlRamReplace ? "NT51926" : "NT51950";
        Dictionary<string, byte[]> bytes = MetadataStateInputs(workflow, state);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        FirmwareInspectionSnapshotInput[] inputs = MetadataBatchInputs(workflow, paths, null, "single");
        (CompositionHostServices v2, CompositionHostServices current) = await MetadataBatchHostsAsync();
        output.WriteLine($"{workflow}/{state} | synthetic or canonical-derived metadata mutation; not Golden");

        FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, inputs, TestContext.Current.CancellationToken);
        FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, inputs, TestContext.Current.CancellationToken);

        string metadataSlot = workflow switch
        {
            ExperienceIds.CtrlRamReplace => CompositionSlotIds.ReplaceBase,
            ExperienceIds.AbMerge => CompositionAddressSpaceIds.TpAInput,
            ExperienceIds.StandardMerge => CompositionAddressSpaceIds.TpInput,
            _ => throw new ArgumentOutOfRangeException(nameof(workflow)),
        };
        AssertMetadataState(expected.InspectionsById[metadataSlot], state);
        AssertMetadataState(actual.InspectionsById[metadataSlot], state);
        AssertMetadataBatchUsingExistingOwner(expected, actual, v2, current, workflow == ExperienceIds.AbMerge ? state : null);
        return (expected, actual);
    }

    private static Dictionary<string, byte[]> MetadataStateInputs(string workflow, string state)
    {
        Dictionary<string, byte[]> bytes = workflow switch
        {
            ExperienceIds.CtrlRamReplace => CtrlRamHostInputs("nt51926-fw200-single-auto-prj-597-20260718", 0x40000),
            ExperienceIds.StandardMerge => V2StandardMergeGoldenTestSupport.ReadInputs(
                V2StandardMergeGoldenTestSupport.ReadGoldenCase("51950", "51950-dp-256k").GetProperty("inputs")),
            ExperienceIds.AbMerge => new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpAbInput] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x80000, 0x39),
                [CompositionAddressSpaceIds.TpAInput] = DeliveryTp("NT51950", 1),
                [CompositionAddressSpaceIds.TpBInput] = DeliveryTp("NT51950", 1),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(workflow)),
        };
        string[] slots = workflow switch
        {
            ExperienceIds.CtrlRamReplace => [CompositionSlotIds.ReplaceBase],
            ExperienceIds.StandardMerge => [CompositionAddressSpaceIds.TpInput],
            ExperienceIds.AbMerge => [CompositionAddressSpaceIds.TpAInput, CompositionAddressSpaceIds.TpBInput],
            _ => throw new ArgumentOutOfRangeException(nameof(workflow)),
        };
        foreach (string slot in slots)
        {
            byte[] original = bytes[slot];
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(original, out FirmwareConfigMetadata metadata));
            bytes[slot] = state == "missing" ? new byte[original.Length] : [.. original];
            if (state == "malformed")
            {
                bytes[slot][checked((int)metadata.StructureStart + FirmwareConfigLayout.FirmwareVersionBarOffset)] ^= 1;
            }
            if (state == "invalid-primary")
            {
                // CreateTp owns this synthetic primary location; leave its Backup and topology intact.
                bytes[slot][0x22200 + FirmwareConfigLayout.FirmwareVersionBarOffset] ^= 1;
            }
        }
        return bytes;
    }

    private static void AssertMetadataState(FirmwareInspectionSnapshot snapshot, string state)
    {
        _ = Assert.NotNull(snapshot.FileStamp);
        if (state == "missing")
        {
            Assert.Null(snapshot.FirmwareConfig);
            return;
        }
        FirmwareConfigMetadataSnapshot config = Assert.IsType<FirmwareConfigMetadataSnapshot>(snapshot.FirmwareConfig);
        Assert.Equal(state is "valid" or "invalid-primary", config.IsFirmwareVersionBarValid);
    }

    private static FirmwareInspectionSnapshotInput[] MetadataBatchInputs(string workflow, Dictionary<string, string> paths,
        ActiveSessionSnapshot? session, string? topology)
    {
        return [.. paths.Select(pair => workflow switch
        {
            ExperienceIds.CtrlRamReplace => new FirmwareInspectionSnapshotInput(pair.Key, pair.Value,
                CtrlRamRequest: new CtrlRamInspectionRequest(session is null ? topology ?? IcNumberSelectionTokens.SingleChip
                    : Assert.Single(Assert.IsType<AcceptedCtrlRamExecutionPlan>(session.ExactCapability?.CtrlRamExecutionPlan).IcNumberSelection.Parts),
                    session?.DraftState as CtrlRamAuthoringDraftState),
                CtrlRamReplaceAddressSpaceId: pair.Key == CompositionSlotIds.ReplaceBase ? CompositionAddressSpaceIds.ReferenceBase : pair.Key,
                ExactCapability: session?.ExactCapability),
            ExperienceIds.AbMerge => new FirmwareInspectionSnapshotInput(pair.Key, pair.Value,
                AbMergeAddressSpaceId: pair.Key, AbMergeTopologyToken: topology, ExactCapability: session?.ExactCapability),
            ExperienceIds.StandardMerge => new FirmwareInspectionSnapshotInput(pair.Key, pair.Value,
                TpPath: pair.Key == CompositionAddressSpaceIds.DpInput ? paths[CompositionAddressSpaceIds.TpInput] : null,
                StandardMergeAddressSpaceId: pair.Key, ExactCapability: session?.ExactCapability),
            _ => throw new ArgumentOutOfRangeException(nameof(workflow)),
        })];
    }

    private async Task<(CompositionHostServices V2, CompositionHostServices Current)> MetadataBatchHostsAsync()
    {
        // Only these paired inspections advance these hosts' configuration publications.
        CompositionHostServices v2 = await products.GetOrCompile("metadata-batch-public-host", false,
            () => CreateCtrlRamHostAsync(false));
        CompositionHostServices current = await products.GetOrCompile("metadata-batch-public-host", true,
            () => CreateCtrlRamHostAsync(true));
        return (v2, current);
    }

    private void AssertMetadataBatchUsingExistingOwner(FirmwareInspectionBatchResult expected, FirmwareInspectionBatchResult actual,
        CompositionHostServices v2, CompositionHostServices current, string? abMetadataState = null)
    {
        Assert.True(expected.IsContentStable);
        Assert.True(actual.IsContentStable);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new { expected.FileStamps, expected.UnstableFilePaths, expected.IsContentStable },
            new { actual.FileStamps, actual.UnstableFilePaths, actual.IsContentStable }, "Batch"));
        Assert.Equal(expected.InspectionsById.Keys.Order(StringComparer.Ordinal), actual.InspectionsById.Keys.Order(StringComparer.Ordinal));
        Assert.All(expected.InspectionsById, pair => AssertDeliveredInspectionEqual(pair.Value, actual.InspectionsById[pair.Key], v2, current, abMetadataState));
    }
}
