using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

public sealed partial class MemoryLayoutProjectorTests
{
    /// <summary>Physical projection retains canonical template geometry and attributes the extra DP tail only to the typed extent.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(20, 16)]
    public void SourceEnvelopeProjectsOpaquePreservedTailAtActualLength(int actualLength, int? capturedSourceLength = null)
    {
        int sourceLength = capturedSourceLength ?? actualLength;
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map =
            CreateResolvedMap(ExperienceIds.StandardMerge, ctrlRamMap: false, customRegions: null);
        SourceEnvelopeExtent envelope = new("dp-input", "flash-image", map.ImageMap.MapId,
            Capacity, actualLength, [Capacity], "DP_NONSTANDARD_SIZE_WARNING", sourceLength);
        CompositionInputSlotDefinition dpDefinition = new(
            "dp-input", "dp", CompiledInputArtifactClass.DpFirmware, required: true,
            CompiledInputSlotCardinality.ExactlyOne, [".bin"],
            new ResolvedMapCapacityInputLengthDefinition(), new CompiledNoInputNormalization());
        CompiledInputSlotRequirement dpRequirement = new CompiledInputSlotRequirement(dpDefinition,
            new CompiledExactResolvedMapCapacityInputLengthRequirement(Capacity))
            .ResolveSourceEnvelopeLength(sourceLength);
        CompiledInputContract inputContract = new(
            [dpRequirement],
            [new CompiledInputSpaceBinding("dp-input", "dp-input", CompiledInputInstancePolicy.Singleton)]);
        CompositionPlan plan = new(
            ImageInitialization.Blank("output-image", actualLength, 0),
            [
                new AddressSpace("dp-input", sourceLength, AddressSpaceMutability.Immutable,
                    allowedInputLengths: [sourceLength], expectedInputLengths: [Capacity],
                    unexpectedInputLengthIssueCode: "DP_NONSTANDARD_SIZE_WARNING"),
                new AddressSpace("output-image", actualLength, AddressSpaceMutability.Mutable),
            ],
            [CompositionOperation.CopyRange("copy-dp", 100, "dp-input", new ByteRange(0, sourceLength),
                "output-image", new ByteRange(0, sourceLength), OverlapPolicy.Reject, "retain complete DP")]);
        V2CompilationProvenance provenance = new(
            new ProfileBundleIdentity("bundle-standard-merge", "1.0.0", new string('a', 64), "test-binding"),
            new ProfileBundleEntryIdentity("profile-standard-merge", new string('b', 64)),
            new ResolvedMapV2CompilationContext(map, envelope),
            new CompiledProfilePromotion(CompiledProfilePromotionStage.ExecutableCandidate, []),
            ["test-evidence"], [], []);
        V2CompiledCompositionDetails details = new(
            "profile-standard-merge", "1.0.0", ExperienceIds.StandardMerge,
            CompositionKind.Merge, provenance, inputContract,
            new CompiledRegionAccessContract([], []),
            new CompiledOutputNamingRequirement("standard-merge.bin", allowOverride: true,
                CompiledOutputInvalidCharacterPolicy.Reject, []), null);
        CompiledComposition composition = CompiledComposition.CreateV2RuntimeExecutable(plan, details);
        CapabilityRouteIdentity route = new("NT-SYNTHETIC", ExperienceIds.StandardMerge,
            "selector-free", map.ImageMap.MapId);
        ProjectionFixture fixture = new(route, Capability(route, composition), composition, map,
            map.ImageMap.Regions.Single(static region => region.RegionId == "dp-code"),
            map.ImageMap.Regions.Single(static region => region.RegionId == "tp-code"));
        ActiveSessionSnapshot session = CreateSession(fixture, Slot("dp-input", AuthoringSlotLifecycle.Verified, sourceLength));

        MemoryLayoutSnapshot snapshot = MemoryLayoutProjector.Project(
            fixture.Capability, session, fixture.Capability.CompiledComposition);

        Assert.Equal(actualLength, snapshot.Capacity);
        Assert.Same(envelope, snapshot.SourceEnvelope);
        if (actualLength > Capacity)
        {
            Assert.Equal(MemoryLayoutFactStatus.Unavailable, snapshot.ReadOnlyRanges.Status);
            Assert.Equal(MemoryLayoutFactUnavailableReason.OutputExtentNotCoveredByAccessPolicy,
                snapshot.ReadOnlyRanges.UnavailableReason);
            Assert.Empty(snapshot.ReadOnlyRanges.Values);
            MemoryLayoutSegment tail = Assert.Single(snapshot.AfterSegments,
                segment => segment.Range == new ByteRange(Capacity, actualLength - Capacity));
            Assert.Null(tail.CanonicalRegion);
            Assert.Equal(sourceLength == actualLength ? MemoryContentRole.Dp : MemoryContentRole.General, tail.ContentRole);
            Assert.Equal(sourceLength == actualLength ? "dp-input" : null, tail.SourceSlotId);
            string[] expectedOperations = sourceLength == actualLength ? ["copy-dp"] : [];
            Assert.Equal(expectedOperations, tail.ContributingOperations.Select(static operation => operation.OperationId));
        }
        else
        {
            Assert.Equal(MemoryLayoutFactStatus.KnownWithValues, snapshot.ReadOnlyRanges.Status);
            Assert.Equal(MemoryLayoutFactUnavailableReason.None, snapshot.ReadOnlyRanges.UnavailableReason);
            Assert.DoesNotContain(snapshot.AfterSegments,
                static segment => segment.CanonicalRegion is null);
        }
        Assert.DoesNotContain(snapshot.CanonicalRegions,
            static region => region.Range.EndExclusive > Capacity);
        Assert.Equal(actualLength, snapshot.AfterSegments[^1].Range.EndExclusive);
        Assert.Equal(MemoryLayoutFactUnavailableReason.NotDeclared, snapshot.DpVersionLocations.UnavailableReason);
    }
}
