// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class IcRuntimeReferenceContextTests
{
    /// <summary>Captured metadata is bound to the exact physical selection and immutable reference.</summary>
    [Theory]
    [InlineData("member")]
    [InlineData("mode")]
    [InlineData("topology")]
    [InlineData("map")]
    [InlineData("reference")]
    [InlineData("missing-reference")]
    [InlineData("missing-map")]
    [InlineData("artifact-size")]
    public void IcCapturedMetadataRefusesForeignPhysicalFacts(string changedFact)
    {
        FirmwareMapGeometry geometry = Geometry();
        FirmwareResolvedMetadataStructure metadata = ResolvedMetadata(geometry, 0, out FirmwareImageMap map,
            changedFact == "artifact-size" ? 16 : 8);
        FirmwareArtifactIdentity identity = new FirmwareArtifactPayload("reference", [1, 0, 0, 0, 0, 0, 0, 0]).Identity;

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(
            Identity(changedFact == "member" ? "other" : "member"),
            changedFact == "mode" ? ExperienceIds.StandardMerge : ExperienceIds.CtrlRamReplace,
            changedFact == "map" ? "other-map" : "map", geometry, [],
            topologySelection: changedFact == "topology"
                ? new TopologySelection(1, "one", TopologySelectionSource.Requested, "selection") : null,
            resolvedMetadataStructures: [metadata], metadataMap: changedFact == "missing-map" ? null : map,
            metadataArtifactIdentity: changedFact == "missing-reference" ? null
                : changedFact == "reference" ? identity : metadata.ArtifactIdentity));
    }

    /// <summary>IC declarations refuse unresolved end flags and declarations outside the physical map.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IcEndFlagRefusesUnresolvedAndOutOfRange(bool unresolved)
    {
        FirmwareNvtEndFlagResolution endFlag = unresolved ? FirmwareNvtEndFlagResolution.Unresolved :
            FirmwareNvtEndFlagResolution.Declared(OutOfRangeEndFlag());

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(), [], nvtEndFlagResolution: endFlag));
    }

    /// <summary>An explicit requirement cannot accept a contradictory or absent topology.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void IcPhysicalRequirementRefusesWrongSelection(int count)
    {
        TopologySelection? topology = count == 0 ? null :
            new TopologySelection(count, "selection", TopologySelectionSource.Requested, "count");

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(), [], topology,
            topologyRequirement: TopologyRequirement.RequireSingleChip()));
    }

    /// <summary>Physical bank declarations must be unique, nonoverlapping exact map regions.</summary>
    [Theory]
    [InlineData("region")]
    [InlineData("range")]
    [InlineData("duplicate")]
    [InlineData("overlap")]
    public void IcPhysicalBanksRefuseInvalidDeclarations(string changedFact)
    {
        IcPhysicalBankContext first = new("a-bank", changedFact == "region" ? "missing" : "root",
            new ByteRange(0, changedFact == "range" ? 4 : 8));
        IcPhysicalBankContext[] banks = changedFact is "duplicate" or "overlap"
            ? [first, new IcPhysicalBankContext(changedFact == "duplicate" ? "a-bank" : "b-bank", "root", new ByteRange(0, 8))]
            : [first];

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.AbMerge, "map", Geometry(), banks));
    }

    /// <summary>Source envelopes must retain the declared template map, capacity and root region.</summary>
    [Theory]
    [InlineData("map")]
    [InlineData("capacity")]
    [InlineData("root")]
    public void IcSourceEnvelopeRefusesForeignTemplate(string changedFact)
    {
        SourceEnvelopeExtent envelope = new("reference", changedFact == "root" ? "other" : "root",
            changedFact == "map" ? "other" : "map", changedFact == "capacity" ? 4 : 8, 16, [8], "warning");

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(), [], sourceEnvelope: envelope));
    }

    /// <summary>Physical resolution rejects applicability before producing captured metadata authority.</summary>
    [Theory]
    [InlineData("member")]
    [InlineData("mode")]
    [InlineData("capacity")]
    public void IcMetadataResolverRefusesInapplicableInputs(string changedFact)
    {
        FirmwareResolvedMetadataStructure metadata = ResolvedMetadata(Geometry(), 0, out FirmwareImageMap map);
        FirmwareMapResolutionInputs inputs = new(changedFact == "member" ? "other" : "member",
            changedFact == "mode" ? ExperienceIds.StandardMerge : ExperienceIds.CtrlRamReplace,
            changedFact == "capacity" ? 16 : 8, null,
            [new FirmwareArtifactPayload("reference", new byte[8])]);

        _ = Assert.Throws<ArgumentException>(() => FirmwareFamilyResolutionDefinition.ResolvePhysicalMetadataStructure(
            map, metadata.StructureDefinition, inputs));
    }

    /// <summary>Region names do not become a second source of declared IC bank instances.</summary>
    [Fact]
    public void IcPhysicalContextDoesNotInferBanksFromRegionNames()
    {
        FirmwareMapGeometry geometry = new("flash", 8,
        [
            new FirmwareRegion("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(0, 8), FirmwareWriteConstraint.ExplicitRange),
            new FirmwareRegion("a-bank", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange),
            new FirmwareRegion("b-bank", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(4, 4), FirmwareWriteConstraint.ExplicitRange),
        ]);
        IcPhysicalMapCompilationContext context = new(Identity(), ExperienceIds.AbMerge, "map", geometry, []);

        Assert.Empty(context.Banks);
        Assert.Empty(context.BankInstances);
    }

    private static FirmwareNvtEndFlag OutOfRangeEndFlag()
    {
        FirmwareMetadataStructure structure = new("backup", "reference", 1,
            new FirmwareMarkerRelativeLocator(new FirmwareAddressedRange("flash", new ByteRange(16, 4)),
                FirmwareNvtEndFlag.MarkerBytes.ToArray(), new FirmwareUniqueMarkerSelection(),
                FirmwareNvtEndFlag.BackupStartOffsetFromMarker, "root"), [], []);
        return FirmwareNvtEndFlag.FromStructures([structure]) ??
            throw new InvalidOperationException("The synthetic declaration must yield an end flag.");
    }
}
