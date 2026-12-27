// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

public sealed partial class IcContextReviewRegressionTests
{
    /// <summary>Shared physical access preserves the V2 exception instead of throwing an invalid cast.</summary>
    [Fact]
    public void V2LogicalPhysicalReadRetainsException()
    {
        CompiledComposition logical = MemoryLayoutProjectorTestSupport.CreateLogicalGeneralMergeComposition();

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() =>
            logical.V2Details.Provenance.PhysicalContext);

        Assert.Equal("Logical-output provenance does not contain a resolved firmware image map.", refusal.Message);
    }

    /// <summary>An IC metadata entry comes from its physical IC map and carries no firmware family.</summary>
    [Fact]
    public void IcMetadataEntryCarriesNoFamilySource()
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        MetadataPlanEntry entry = IcCompilationContractTestFixture.Metadata(composition, map).Entries[0];

        _ = Assert.IsType<MetadataPlanMapSource.IcMap>(entry.MapSource);
        Assert.Null(entry.FamilySource);
    }

    /// <summary>An IC bank without a resolver result exposes geometry and publishes no fabricated map.</summary>
    [Fact]
    public void IcLocalBankWithoutResolverMapPublishesNoFabricatedMap()
    {
        CompiledComposition bank = IcCompilationContractTestFixture.Bank();
        CompiledComposition local = bank.V2Details.Provenance.PhysicalContext.BankReference!.Banks[0].LocalComposition;

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() =>
            local.V2Details.Provenance.ResolvedMap);

        Assert.Equal("Logical-output provenance does not contain a resolved firmware image map.", refusal.Message);
        Assert.NotEmpty(local.V2Details.Provenance.PhysicalContext.Geometry.Regions);
    }

    /// <summary>An IC context with a real resolver map publishes the exact physical geometry through bank placement.</summary>
    [Fact]
    public void IcResolvedBankPlacementRetainsThePhysicalGeometryReference()
    {
        CompiledComposition source = CompositionRunRequestV2TestSupport.CreateRuntimeReferenceCandidate(useNestedCtrlRamMap: true);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolved = source.V2Details.Provenance.ResolvedMap;
        IcPhysicalMapCompilationContext physical = new(IcCompilationContractTestFixture.Identity(),
            ExperienceIds.CtrlRamReplace, resolved.ImageMap.MapId, resolved.ImageMap.Geometry, [], resolvedMap: resolved);
        CompiledComposition local = IcCompilationContractTestFixture.Recontextualize(source, physical);
        FirmwareRegion region = Assert.Single(physical.Geometry.Regions,
            static candidate => candidate.Kind == FirmwareRegionKind.CtrlRam);
        MemoryLayoutBankRegion placed = new(new MemoryLayoutBankLocator("b-bank", "flash", new ByteRange(4, 4)),
            local.V2Details.Provenance.ResolvedMap, region);

        Assert.Same(resolved, local.V2Details.Provenance.ResolvedMap);
        Assert.Same(physical.Geometry, placed.LocalGeometry);
        Assert.Same(region, placed.LocalRegion);
    }

    /// <summary>An IC metadata entry matches only the exact context it was declared from.</summary>
    [Fact]
    public void IcMetadataEntryMatchesOnlyItsOwnContext()
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        CompiledComposition other = IcCompilationContractTestFixture.Static().Composition;
        MetadataPlanEntry entry = IcCompilationContractTestFixture.Metadata(composition, map).Entries[0];

        Assert.True(entry.MatchesCompilationContext(composition.V2Details.Provenance.PhysicalContext));
        Assert.False(entry.MatchesCompilationContext(other.V2Details.Provenance.PhysicalContext));
    }

    /// <summary>V2 memory context rejects logical provenance before checking route identity.</summary>
    [Fact]
    public void V2CompilationRetainsLogicalMemoryContextExceptionOrder()
    {
        CompiledComposition logical = MemoryLayoutProjectorTestSupport.CreateLogicalGeneralMergeComposition();
        FirmwareImageMap map = IcCompilationContractTestFixture.Static().Map;
        MemoryLayoutContextMap memory = new("NT-SYNTHETIC", "synthetic-standard", "1.0.0", new string('a', 64), map);
        CapabilityRouteIdentity identity = new("NT-SYNTHETIC", ExperienceIds.CtrlRamReplace, "1-ic", "map");
        CanonicalCapabilityCompilationContract contract = new(logical.V2Details.ProfileId, logical.V2Details.ProfileVersion,
            logical.V2Details.Provenance.DefinitionContentHash, ["generic"],
            CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
            memory.SemanticBindingIds, allowsLogicalOutput: true);

        _ = Assert.Throws<InvalidOperationException>(() => contract.ValidateCompilation(identity, logical,
            new MetadataPlanDefinition([]), null, memory));
    }
}
