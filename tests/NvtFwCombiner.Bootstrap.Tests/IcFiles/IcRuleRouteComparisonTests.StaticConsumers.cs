// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises static consumers using the capability admitted by each public host.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Static classification, metadata, memory and preview retain V2 behavior without a resolver map.</summary>
        [Theory]
        [MemberData(nameof(StaticStandardMergeCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task StaticIcConsumersWithoutResolverMap(string ic, string referenceIc, string caseId)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            using TempWorkspace workspace = TempWorkspace.Create("static-ic-consumers");
            (CompositionHostServices v2, CompositionHostServices current, ActiveSessionSnapshot expectedSession,
                ActiveSessionSnapshot actualSession, Dictionary<string, string> paths) =
                await Comparison.PreparePublishedStandardMergeAsync(ic, referenceIc, workspace, caseId);
            ResolvedCapability right = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
            Assert.NotNull(right.CompiledComposition.V2Details.Provenance.IcIdentity);
            Assert.Null(right.CompiledComposition.V2Details.Provenance.RetainedResolvedMap);

            await Comparison.AssertStaticIcInspectionsEqualAsync(ic, paths, expectedSession, actualSession, v2, current);
            AssertStaticIcMemoryEqual(expectedSession, actualSession);
            CompositionRunResult expectedPreview = await v2.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(expectedSession, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
            CompositionRunResult actualPreview = await current.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(actualSession, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
            AssertCtrlRamHostOutputsEqual(expectedPreview, actualPreview);
        }
    }

    private async Task AssertStaticIcInspectionsEqualAsync(string ic, Dictionary<string, string> paths,
        ActiveSessionSnapshot expectedSession, ActiveSessionSnapshot actualSession,
        CompositionHostServices v2, CompositionHostServices current)
    {
        FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, MetadataBatchInputs(ExperienceIds.StandardMerge, paths, expectedSession, null),
            TestContext.Current.CancellationToken);
        FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, MetadataBatchInputs(ExperienceIds.StandardMerge, paths, actualSession, null),
            TestContext.Current.CancellationToken);

        Assert.All(expected.InspectionsById, pair =>
        {
            _ = Assert.IsType<CompiledFirmwareArtifactClassification>(pair.Value.ArtifactClassification);
            _ = Assert.IsType<CompiledFirmwareArtifactClassification>(actual.InspectionsById[pair.Key].ArtifactClassification);
        });
        _ = Assert.IsType<FirmwareConfigMetadataSnapshot>(expected.InspectionsById[CompositionAddressSpaceIds.TpInput].FirmwareConfig);
        _ = Assert.IsType<FirmwareConfigMetadataSnapshot>(actual.InspectionsById[CompositionAddressSpaceIds.TpInput].FirmwareConfig);
        AssertMetadataBatchUsingExistingOwner(expected, actual, v2, current);
    }

    private static void AssertStaticIcMemoryEqual(ActiveSessionSnapshot expectedSession, ActiveSessionSnapshot actualSession)
    {
        ResolvedCapability left = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
        ResolvedCapability right = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
        MemoryLayoutSnapshot expected = MemoryLayoutProjector.Project(left, expectedSession, left.CompiledComposition);
        MemoryLayoutSnapshot actual = MemoryLayoutProjector.Project(right, actualSession, right.CompiledComposition);

        Assert.Equal(left.CapabilityFingerprint, expected.CapabilityFingerprint);
        Assert.Equal(right.CapabilityFingerprint, actual.CapabilityFingerprint);
        Assert.Equal(left.CompiledComposition.CompilationFingerprint, expected.CompilationFingerprint);
        Assert.Equal(right.CompiledComposition.CompilationFingerprint, actual.CompilationFingerprint);
        Assert.Equal(left.ResolutionToken, expected.ResolutionToken);
        Assert.Equal(right.ResolutionToken, actual.ResolutionToken);
        Assert.Equal(expectedSession.AuthoringRevision, expected.AuthoringRevision);
        Assert.Equal(actualSession.AuthoringRevision, actual.AuthoringRevision);
        Assert.Equal(expected.RouteId, actual.RouteId);
        Assert.Equal(expected.WorkflowId, actual.WorkflowId);
        Assert.Equal(expected.GeometryKind, actual.GeometryKind);
        Assert.Equal(expected.MapId, actual.MapId);
        Assert.Equal(expected.AddressSpaceId, actual.AddressSpaceId);
        Assert.Equal(expected.Capacity, actual.Capacity);
        Assert.Equal(expected.BlankFillByte, actual.BlankFillByte);
        Assert.Equal(expected.CanViewIndividualBanks, actual.CanViewIndividualBanks);
        Assert.NotEmpty(actual.AfterSegments);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.CanonicalRegions, actual.CanonicalRegions, "Memory.Regions"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.SourceEnvelope, actual.SourceEnvelope, "Memory.Envelope"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.BeforeSegments, actual.BeforeSegments, "Memory.Before"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.AfterSegments, actual.AfterSegments, "Memory.After"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.AfterDisplayGroups, actual.AfterDisplayGroups, "Memory.Groups"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.PendingItems, actual.PendingItems, "Memory.Pending"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.SectionLocators, actual.SectionLocators, "Memory.Sections"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Banks, actual.Banks, "Memory.Banks"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.ReadOnlyRanges, actual.ReadOnlyRanges, "Memory.ReadOnly"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.DpVersionLocations, actual.DpVersionLocations, "Memory.Versions"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Steps, actual.Steps, "Memory.Steps"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.OutputWrites, actual.OutputWrites, "Memory.Writes"));
    }
}
