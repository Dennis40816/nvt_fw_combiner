using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>End flags remain source observations and annotations of the existing display tree.</summary>
public sealed class MemoryLayoutEndFlagTests
{
    /// <summary>Pending declarations, exact hits, moved flags and missing rules stay distinct.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void FourStatesReuseInspectionWithoutChangingExecutionFacts(int state)
    {
        const long capacity = NvtEndFlagTestData.Capacity;
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", capacity, 0xFF),
            [new AddressSpace("tp-input", capacity, AddressSpaceMutability.Immutable),
             new AddressSpace("output-image", capacity, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("tp", 1, "tp-input", new(0, capacity), "output-image", new(0, capacity),
                OverlapPolicy.Reject, "Copy the TP input.")]);
        FirmwareFamilyResolutionDefinition family = NvtEndFlagTestData.Family();
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = family.ResolveMapWithinForProfile(
            new FirmwareMapResolutionInputs("NT-SYNTHETIC", ExperienceIds.StandardMerge, capacity, null, []),
            new HashSet<string>(StringComparer.Ordinal) { "map" }, new HashSet<string>(StringComparer.Ordinal)).ResolvedMap!;
        CompiledComposition composition = CompiledCompositionTestFactory.Create(plan,
            new("end-flag", "1.0.0", "NT-SYNTHETIC", ExperienceIds.StandardMerge, ExperienceIds.StandardMerge, CompositionKind.Merge),
            "output.bin", nonReferenceArtifactClass: CompiledInputArtifactClass.TpFirmware,
            resolvedMapOverride: state == 4 ? null : map);
        CapabilityRouteIdentity route = new("NT-SYNTHETIC", ExperienceIds.StandardMerge, "none",
            composition.V2Details.Provenance.PhysicalContext.MapId);
        ResolvedCapability capability = Capability(route, composition);
        composition = capability.CompiledComposition;
        CompiledInputSpaceBinding binding = Assert.Single(composition.V2Details.InputContract.SpaceBindings);
        AuthoringRevision revision = new(1);
        byte[] bytes = NvtEndFlagTestData.Image(state == 3 ? NvtEndFlagTestData.MovedMarker : NvtEndFlagTestData.DeclaredMarker);
        AuthoringInputSlotStatus status = InspectWithWorkflowOwner(capability, revision,
            new(binding.SlotId, true, ResolvedChildReadiness.Ready, true, null, null), binding.AddressSpaceId, bytes, "tp.bin");
        if (state == 4)
        {
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(bytes, family.ResolveNvtEndFlag("map"), out FirmwareConfigMetadata backup, out _));
            status = new(route, capability.ResolutionToken, revision, capability.CapabilityFingerprint, composition.CompilationFingerprint,
                new(binding.SlotId, true, ResolvedChildReadiness.Ready, true, null, null), binding.AddressSpaceId,
                AuthoringSlotLifecycle.Verified, status.FileStamp, null, observation: new([], [], backup: backup));
        }
        ActiveSessionSnapshot session = new(route.WorkflowId, capability.ResolutionToken, revision, route.RouteId,
            capability.CapabilityFingerprint, true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant],
            [state == 1 ? Slot(binding.SlotId, AuthoringSlotLifecycle.Empty) :
                new AuthoringSlotState(binding.SlotId, "tp.bin", status.FileStamp, status.InspectionLifecycle!.Value)],
            null, null, [], composition.CompilationFingerprint, capability, state == 1 ? [] : [status]);
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(capability, session, composition);
        MemoryLayoutEndFlag flag = Assert.Single(layout.EndFlags, flag => !flag.IsExpected);
        Assert.Equal(state == 1, flag.IsPending);
        Assert.Equal(state == 3, flag.IsMismatch);
        Assert.Equal(state == 1 ? null : state == 3 ? NvtEndFlagTestData.MovedMarker : NvtEndFlagTestData.DeclaredMarker, flag.Marker);
        Assert.Equal(state == 4 ? null : NvtEndFlagTestData.DeclaredMarker, flag.ExpectedMarker);
        Assert.Equal(state == 3 ? 2 : 1, layout.EndFlags.Count);
        IReadOnlyList<MemoryLayoutNode> nodes = MemoryLayoutProjector.ProjectDisplayTree(layout);
        Assert.All(layout.EndFlags, expected => Assert.Single(nodes.SelectMany(root => root.Children.Prepend(root)),
            node => node.EndFlags.Contains(expected)));
        Assert.Equal(plan.OrderedOperations, layout.Steps.Values);
        _ = Assert.Single(layout.OutputWrites.Values);
        Assert.All(nodes.SelectMany(root => root.Children), child => Assert.Empty(child.Children));
    }

    /// <summary>Annotations choose a containing region, gap, or the file when the envelope crosses children.</summary>
    [Theory]
    [InlineData(8, 2, MemoryLayoutNodeKind.Region)]
    [InlineData(10, 2, MemoryLayoutNodeKind.Gap)]
    [InlineData(8, 4, MemoryLayoutNodeKind.Input)]
    [InlineData(15, 2, null)]
    public void AnnotationUsesDeepestPublishedContainerAndNeverAddsNodes(long start, long length, MemoryLayoutNodeKind? kind)
    {
        FirmwareRegion[] regions =
        [new("image", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image, new(0, 16), FirmwareWriteConstraint.WholeRegion),
         new("dp-code", "image", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code, new(0, 8), FirmwareWriteConstraint.WholeRegion),
         new("tp-code", "image", FirmwareRegionOwner.Tp, FirmwareRegionKind.Code, new(8, 8), FirmwareWriteConstraint.WholeRegion),
         new("config", "tp-code", FirmwareRegionOwner.Tp, FirmwareRegionKind.Data, new(8, 2), FirmwareWriteConstraint.WholeRegion),
         new("tail", "tp-code", FirmwareRegionOwner.Unknown, FirmwareRegionKind.Unmapped, new(10, 6), FirmwareWriteConstraint.Forbidden)];
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", 16, 0xFF), MergePlan().AddressSpaces,
            [CompositionOperation.CopyRange("dp", 1, "dp-input", new(0, 8), "output-image", new(0, 8), OverlapPolicy.Reject, "DP"),
             CompositionOperation.CopyRange("tp", 2, "tp-input", new(8, 8), "output-image", new(8, 8), OverlapPolicy.Reject, "TP")]);
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge, plan, customRegions: regions);
        ActiveSessionSnapshot session = CreateSession(fixture, Slot("dp-input", AuthoringSlotLifecycle.Verified, 16),
            Slot("tp-input", AuthoringSlotLifecycle.Verified, 16));
        MemoryLayoutSnapshot original = MemoryLayoutProjector.Project(fixture.Capability, session, fixture.Composition);
        MemoryLayoutEndFlag flag = new("tp-input", new(original.AddressSpaceId, new(start, length)), start, start, false, false);
        MemoryLayoutProjectedFacts facts = new(original.ReadOnlyRanges, original.DpVersionLocations, original.Steps,
            original.OutputWrites, original.InputAreas, [flag]);
        MemoryLayoutSnapshot layout = new(fixture.Capability, session, original.Capacity, original.BeforeSegments,
            original.AfterSegments, original.PendingItems, original.SectionLocators, original.Banks, facts);
        MemoryLayoutNode[] before = [.. MemoryLayoutProjector.ProjectDisplayTree(original).SelectMany(root => root.Children.Prepend(root))];
        MemoryLayoutNode[] after = [.. MemoryLayoutProjector.ProjectDisplayTree(layout).SelectMany(root => root.Children.Prepend(root))];
        Assert.Equal(before.Select(node => (node.Id, string.Join(',', node.Ranges))), after.Select(node => (node.Id, string.Join(',', node.Ranges))));
        if (kind is null) { Assert.All(after, node => Assert.Empty(node.EndFlags)); }
        else { Assert.Equal(kind, Assert.Single(after, node => node.EndFlags.Contains(flag)).Kind); }
        Assert.Equal(original.AfterSegments, layout.AfterSegments);
        Assert.Equal(original.OutputWrites, layout.OutputWrites);
    }
}
