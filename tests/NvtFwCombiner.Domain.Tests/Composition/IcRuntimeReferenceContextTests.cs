// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Physical reference contracts retain exact source facts without family impersonation.</summary>
public sealed partial class IcRuntimeReferenceContextTests
{
    /// <summary>V2 facts are projections of the original resolved map, including its exact geometry object.</summary>
    [Fact]
    public void V2PhysicalReadModelDelegatesToResolvedMap()
    {
        FirmwareMapGeometry geometry = Geometry();
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["member"], [ExperienceIds.CtrlRamReplace], TopologyRequirement.NoTopologyConstraint(), 8),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", geometry.Regions, ["synthetic-evidence"])], [], ["synthetic-evidence"]);
        FirmwareFamilyResolutionDefinition family = new("synthetic-family", "1.0.0", new string('a', 64), [map], []);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolved = family.ResolveMap(
            new FirmwareMapResolutionInputs("member", ExperienceIds.CtrlRamReplace, 8, null, [])).ResolvedMap!;
        RuntimeReferenceReplaceV2CompilationContext context = new(resolved, true, ["write"]);

        Assert.Same(resolved.ImageMap.Geometry, context.Geometry);
        Assert.Equal(resolved.ImageMap.MapId, context.MapId);
        Assert.Equal(resolved.MemberId, context.MemberId);
        Assert.Equal(resolved.TopologySelection, context.TopologySelection);
        Assert.True(context.AllowsConditionalProcessor);
        Assert.Equal(["write"], context.ProcessorWriteViewIds);
    }

    /// <summary>Every newly retained runtime fact contributes to the one IC compilation fingerprint.</summary>
    [Theory]
    [InlineData("conditional")]
    [InlineData("write-view")]
    [InlineData("expected-length")]
    [InlineData("warning")]
    [InlineData("source-slot")]
    [InlineData("alignment")]
    [InlineData("topology-requirement")]
    [InlineData("resolved-metadata")]
    [InlineData("display-name")]
    public void ChangedIcRuntimeFactsChangeBothFingerprints(string changedFact)
    {
        CompiledComposition baseline = Composition();
        CompiledComposition changed = Composition(changedFact);
        string capability = new('c', 64);

        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
        Assert.NotEqual(baseline.BindCapabilityFingerprint(capability).CompilationFingerprint,
            changed.BindCapabilityFingerprint(capability).CompilationFingerprint);
    }

    /// <summary>IC and V2 runtime contexts require an envelope strictly beyond the complete tiled template.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(7)]
    public void IcRuntimeEnvelopeMustExtendBeyondTemplate(long actualLength)
    {
        SourceEnvelopeExtent envelope = new("reference", "root", "map", 8, actualLength, [8], "length-warning");

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(), [], sourceEnvelope: envelope));
    }

    /// <summary>Runtime processor authority cannot be attached to a static IC workflow.</summary>
    [Fact]
    public void StaticIcContextRefusesConditionalProcessorAuthority()
    {
        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.StandardMerge, "map", Geometry(), [], allowsConditionalProcessor: true));
    }

    /// <summary>Write-view identity uniqueness is ordinal, as in the V2 runtime context.</summary>
    [Fact]
    public void IcRuntimeContextRefusesDuplicateWriteViews()
    {
        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(), [], processorWriteViewIds: ["write", "write"]));
    }

    /// <summary>Equal IC reference facts remain deterministic before and after capability binding.</summary>
    [Fact]
    public void EquivalentIcRuntimeFactsPreserveFingerprint()
    {
        Assert.Equal(Composition().CompilationFingerprint, Composition().CompilationFingerprint);
    }

    private static CompiledComposition Composition(string? changedFact = null, IEnumerable<FirmwareArtifactIdentity>? capturedArtifacts = null)
    {
        FirmwareMapGeometry geometry = Geometry(changedFact == "alignment" ? 2 : 1);
        SourceEnvelopeExtent envelope = new(changedFact == "source-slot" ? "other-slot" : "reference", "root", "map", 8, 16,
            changedFact == "expected-length" ? [8, 16] : [8], changedFact == "warning" ? "other-warning" : "length-warning");
        FirmwareResolvedMetadataStructure metadata = ResolvedMetadata(geometry,
            (byte)(changedFact == "resolved-metadata" ? 1 : 0), out FirmwareImageMap metadataMap,
            artifactLength: checked((int)envelope.ActualOutputLength));
        IcPhysicalMapCompilationContext context = new(Identity(), ExperienceIds.CtrlRamReplace, "map", geometry, [],
            sourceEnvelope: envelope, allowsConditionalProcessor: changedFact == "conditional",
            processorWriteViewIds: changedFact == "write-view" ? ["other-write"] : ["write"],
            topologyRequirement: changedFact == "topology-requirement" ? TopologyRequirement.NoTopologyConstraint() : null,
            resolvedMetadataStructures: [metadata],
            displayName: changedFact == "display-name" ? "Declared label" : null,
            metadataMap: metadataMap, metadataArtifactIdentity: metadata.ArtifactIdentity,
            capturedArtifacts: capturedArtifacts);
        V2CompilationProvenance provenance = new(context.IcIdentity!, context,
            new CompiledProfilePromotion(CompiledProfilePromotionStage.Compilable, []), ["synthetic-evidence"], [], []);
        CompiledInputContract input = new([CompiledInputSlotTestFactory.Create("reference", "reference",
            CompiledInputArtifactClass.ReferenceImage, true, CompiledInputSlotCardinality.ExactlyOne, [".bin"],
            new CompiledExactResolvedMapCapacityInputLengthRequirement(16), new CompiledNoInputNormalization())],
            [new CompiledInputSpaceBinding("reference", "reference", CompiledInputInstancePolicy.Singleton)]);
        V2CompiledCompositionDetails details = new("synthetic-profile", "1.0.0", ExperienceIds.CtrlRamReplace,
            CompositionKind.Replace, provenance, input, new CompiledRegionAccessContract([], []),
            new CompiledOutputNamingRequirement("synthetic.bin", false, CompiledOutputInvalidCharacterPolicy.Reject, []));
        CompositionPlan plan = new(ImageInitialization.Reference("output", "reference", 16),
            [new AddressSpace("reference", 16, AddressSpaceMutability.Immutable),
             new AddressSpace("output", 16, AddressSpaceMutability.Mutable)], []);
        return CompiledComposition.CreateV2(plan, details);
    }

    private static FirmwareResolvedMetadataStructure ResolvedMetadata(FirmwareMapGeometry geometry, byte value, out FirmwareImageMap map, int artifactLength = 8)
    {
        FirmwareMetadataStructureDefinition definition = new("synthetic-metadata", 1,
            [new FirmwareMetadataField("value", 0, 1, FirmwareMetadataEncoding.UnsignedInteger,
                FirmwareMetadataByteOrder.LittleEndian)], []);
        FirmwareMetadataStructure structure = new("synthetic-structure", "reference", definition,
            new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange("flash", new ByteRange(0, 1)), "root"));
        map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["member"], [ExperienceIds.CtrlRamReplace], TopologyRequirement.NoTopologyConstraint(), 8),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", geometry.Regions, ["synthetic-evidence"])],
            [new FirmwareMetadataSet("metadata", [structure], ["synthetic-evidence"])], ["synthetic-evidence"]);
        byte[] bytes = new byte[artifactLength];
        bytes[0] = value;
        return FirmwareFamilyResolutionDefinition.ResolvePhysicalMetadataStructure(map, structure,
            new FirmwareMapResolutionInputs("member", ExperienceIds.CtrlRamReplace, 8, null,
                [new FirmwareArtifactPayload("reference", bytes)])).Resolved!;
    }

    private static FirmwareMapGeometry Geometry(int alignment = 1)
    {
        return new("flash", 8, [new FirmwareRegion("root", null, FirmwareRegionOwner.System,
            FirmwareRegionKind.Image, new ByteRange(0, 8), FirmwareWriteConstraint.ExplicitRange, alignment)]);
    }

    private static IcCompilationIdentity Identity(string member = "member")
    {
        string digest = new('a', 64);
        return new(digest, new IcTreeSourceIdentity(digest, 1, 1), "ic/synthetic.yaml", digest,
            "binding", "rule", "plan", "naming", digest, "layout", member);
    }
}
