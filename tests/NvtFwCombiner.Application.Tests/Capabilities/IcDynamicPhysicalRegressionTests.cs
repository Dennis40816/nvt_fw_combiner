// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Exercises envelope extents and immutable physical authority without real firmware.</summary>
public sealed class IcDynamicPhysicalRegressionTests
{
    /// <summary>A captured source may exceed its declared map only through the explicit envelope.</summary>
    [Fact]
    public void EnvelopeMetadataRetainsActualSourceLength()
    {
        IcPhysicalMapCompilationContext context = CreateEnvelopeMetadataContext(includeEnvelope: true);

        Assert.Equal(8, context.CapacityBytes);
        Assert.Equal(16, Assert.Single(context.ResolvedMetadataStructures).ArtifactIdentity.LengthBytes);
    }

    /// <summary>A longer captured source cannot silently become a map-capacity artifact.</summary>
    [Fact]
    public void UndeclaredLongMetadataEnvelopeIsRefused()
    {
        _ = Assert.Throws<ArgumentException>(() => CreateEnvelopeMetadataContext(includeEnvelope: false));
    }

    /// <summary>A metadata plan from another receipt cannot enter an otherwise equal contract.</summary>
    [Fact]
    public void ForeignPhysicalSnapshotCannotEnterMetadataPlan()
    {
        (CompiledComposition composition, FirmwareImageMap _) = IcCompilationContractTestFixture.Static();
        (CompiledComposition foreign, FirmwareImageMap map) = IcCompilationContractTestFixture.Static(receipt: 'b');
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(foreign, map);
        CapabilityRouteIdentity identity = new("NT-SYNTHETIC", ExperienceIds.StandardMerge, "selector-free", "map");
        CanonicalCapabilityCompilationContract contract = CanonicalCapabilityCompilationContract.FromCompiled(identity, composition);

        _ = Assert.Throws<ArgumentException>(() => contract.ValidateCompilation(identity, composition, metadata, null));
    }

    /// <summary>Changed placement reaches the bank-context guard rather than an invalid geometry fixture.</summary>
    [Fact]
    public void ChangedBankPlacementCannotReusePhysicalAuthority()
    {
        IcPhysicalMapCompilationContext physical = (IcPhysicalMapCompilationContext)IcCompilationContractTestFixture.Bank().V2Details.Provenance.Context;
        IcReferenceBankCompilationContext bank = (IcReferenceBankCompilationContext)physical.BankReference!;
        IcPhysicalBankContext[] changed = [.. physical.Banks.Select(item => item.BankId == "b-bank"
            ? item with { Range = new ByteRange(item.Range.Start + 1, item.Range.Length) } : item)];

        _ = Assert.Throws<ArgumentException>(() => bank.ValidatePhysicalContext(physical.IcIdentity!, physical.ModeId, physical.MapId,
            physical.Geometry, changed, physical.SourceEnvelope, physical.TopologySelection, physical.TopologyRequirement, physical.NvtEndFlagResolution));
    }

    private static IcPhysicalMapCompilationContext CreateEnvelopeMetadataContext(bool includeEnvelope)
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        FirmwareArtifactPayload payload = new("input", new byte[16]);
        FirmwareFamilyResolutionDefinition family = new("synthetic-family", "1.0.0", new string('c', 64), [map],
            map.MetadataSetBindings.Select(static binding => binding.Value));
        FirmwareMapResolutionInputs inputs = new("NT-SYNTHETIC", ExperienceIds.StandardMerge, 8, null, [payload]);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolved = family.ResolveLayoutTemplateWithinForProfile(inputs,
            map.MapId, ImmutableHashSet.Create(StringComparer.Ordinal, map.MapId),
            ImmutableHashSet.Create(StringComparer.Ordinal, "synthetic-structure")).ResolvedMap ??
                throw new InvalidOperationException("The synthetic envelope metadata must resolve.");
        SourceEnvelopeExtent? envelope = includeEnvelope
            ? new SourceEnvelopeExtent("input", "root", map.MapId, 8, 16, [8], "synthetic-length-warning") : null;
        return new IcPhysicalMapCompilationContext(composition.V2Details.Provenance.IcIdentity!, ExperienceIds.StandardMerge,
            map.MapId, map.Geometry, [], sourceEnvelope: envelope, topologyRequirement: map.Applicability.TopologyRequirement,
            resolvedMetadataStructures: resolved.ResolvedMetadataStructures, metadataMap: map,
            metadataArtifactIdentity: payload.Identity, capturedArtifacts: [payload.Identity]);
    }
}
