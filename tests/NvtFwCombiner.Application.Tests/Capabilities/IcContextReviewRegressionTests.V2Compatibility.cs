// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Capabilities;

public sealed partial class IcContextReviewRegressionTests
{
    /// <summary>A V2 bank never publishes the layout envelope warning on its reference slot.</summary>
    [Fact]
    public void V2BankInspectionDoesNotApplyLayoutSourceEnvelopeWarning()
    {
        CompiledComposition composition = LegacyBank();

        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(
            composition, "reference-base", new byte[8]);

        Assert.NotEqual("synthetic-envelope-warning", inspection.IssueCode);
        Assert.DoesNotContain(inspection.Findings, static finding => finding.Identity.IssueCode == "synthetic-envelope-warning");
    }

    /// <summary>Shared physical access preserves the V2 exception instead of throwing an invalid cast.</summary>
    [Fact]
    public void V2LogicalPhysicalReadRetainsException()
    {
        CompiledComposition logical = MemoryLayoutProjectorTestSupport.CreateLogicalGeneralMergeComposition();

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() =>
            logical.V2Details.Provenance.PhysicalContext);

        Assert.Equal("Logical-output provenance does not contain a resolved firmware image map.", refusal.Message);
    }

    /// <summary>Family-only metadata getters retain their typed IC refusal.</summary>
    [Fact]
    public void IcMetadataFamilyReadsRefuseWithFamilyRequiredCode()
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        MetadataPlanEntry entry = IcCompilationContractTestFixture.Metadata(composition, map).Entries[0];

        CompilationContextRefusalException family = Assert.Throws<CompilationContextRefusalException>(() => entry.FamilyDefinition);
        CompilationContextRefusalException resolved = Assert.Throws<CompilationContextRefusalException>(() => entry.ResolvedMap);

        Assert.Equal("compilation.context.family-required", family.Code);
        Assert.Equal("compilation.context.family-required", resolved.Code);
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

    /// <summary>V2 classification accepts equivalent resolver fingerprints while naming keeps exact identity.</summary>
    [Fact]
    public void V2ClassificationRetainsFingerprintEqualityAcrossResolverInstances()
    {
        (CompiledComposition ic, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        CompiledComposition first = LegacyStatic(ic, map);
        CompiledComposition second = LegacyStatic(ic, map);
        FirmwareFamilyResolutionDefinition family = Family(map);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        MetadataPlanEntry entry = new("metadata", "input", "input", family, first.V2Details.Provenance.ResolvedMap,
            binding, binding.Value.Structures[0], ["value"], [MetadataReferencePurpose.Inspection]);

        Assert.NotSame(first.V2Details.Provenance.ResolvedMap, second.V2Details.Provenance.ResolvedMap);
        Assert.True(entry.MatchesClassificationContext(second.V2Details.Provenance.PhysicalContext));
        Assert.False(entry.MatchesCompilationContext(second.V2Details.Provenance.PhysicalContext));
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

    private static CompiledComposition LegacyBank()
    {
        CompiledComposition ic = IcCompilationContractTestFixture.Bank();
        IcReferenceBankCompilationContext original = (IcReferenceBankCompilationContext)ic.V2Details.Provenance.PhysicalContext.BankReference!;
        IPhysicalCompilationContext physical = original.LayoutComposition.V2Details.Provenance.PhysicalContext;
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["NT-SYNTHETIC"], [ExperienceIds.AbMerge], TopologyRequirement.NoTopologyConstraint(), 8),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", physical.Geometry.Regions, ["synthetic-evidence"])], [], ["synthetic-evidence"]);
        SourceEnvelopeExtent envelope = new("reference-base", "root", "map", 8, 8, [16], "synthetic-envelope-warning");
        CompiledComposition layout = LegacyStatic(original.LayoutComposition, map, envelope);
        CompiledComposition localSource = IcCompilationContractTestFixture.LegacyRuntime(ExperienceIds.CtrlRamReplace, null);
        V2CompiledCompositionDetails localDetails = localSource.V2Details;
        CompiledComposition local = CompiledComposition.CreateV2(localSource.Plan,
            new V2CompiledCompositionDetails("synthetic-ctrlram-replace-map", localDetails.ProfileVersion,
                localDetails.ExperienceId, localDetails.CompositionKind, localDetails.Provenance,
                localDetails.InputContract, localDetails.RegionAccessContract, localDetails.OutputNamingRequirement));
        BankReferenceReplaceDefinition definition = new(layout, local);
        CompiledReferenceBank selected = original.Banks[0];
        RuntimeReferenceBankReplaceV2CompilationContext context = new(layout, original.Reference, definition, original.CheckedPlan,
            [new CompiledReferenceBank(selected.BankId, selected.WorkspaceId, selected.OutputRange, selected.Reference, local)]);
        V2CompilationProvenance provenance = new(layout.V2Details.Provenance.Bundle, layout.V2Details.Provenance.ProfileEntry,
            context, ic.V2Details.Provenance.Promotion, ["synthetic-evidence"], [], []);
        return CompiledComposition.CreateV2(original.CheckedPlan, new V2CompiledCompositionDetails(definition.DefinitionId,
            definition.Version, ExperienceIds.CtrlRamReplace, CompositionKind.Replace, provenance,
            ic.V2Details.InputContract, ic.V2Details.RegionAccessContract, ic.V2Details.OutputNamingRequirement));
    }
}
