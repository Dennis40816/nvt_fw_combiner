// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Review regressions preserve V2 failures and close IC authority gaps.</summary>
public sealed partial class IcContextReviewRegressionTests
{
    /// <summary>A V2 logical composition retains the original physical-map exception and message.</summary>
    [Fact]
    public void V2LogicalClassificationRetainsPhysicalMapRefusal()
    {
        CompiledComposition composition = MemoryLayoutProjectorTestSupport.CreateLogicalGeneralMergeComposition();

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() =>
            CompiledFirmwareArtifactClassifier.Classify(composition, new byte[6]));

        Assert.Equal("Logical-output provenance does not contain a resolved firmware image map.", refusal.Message);
    }

    /// <summary>A V2 publication cannot carry an IC metadata entry even when profile and geometry match.</summary>
    [Fact]
    public void V2CompilationRefusesIcMetadataPlan()
    {
        (CompiledComposition ic, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        CompiledComposition legacy = LegacyStatic(ic, map);
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(ic, map);
        CapabilityRouteIdentity identity = new("NT-SYNTHETIC", ExperienceIds.StandardMerge, "1-ic", "map");
        CanonicalCapabilityCompilationContract contract = new(legacy.V2Details.ProfileId, legacy.V2Details.ProfileVersion,
            legacy.V2Details.Provenance.DefinitionContentHash, ["map"], CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
            contract.ValidateCompilation(identity, legacy, metadata, null));

        Assert.Equal("compilation.context.family-required", refusal.Code);
    }

    /// <summary>One metadata plan cannot combine full-image and IC authority.</summary>
    [Fact]
    public void MetadataPlanRefusesMixedIcAndFullImageEntries()
    {
        (CompiledComposition ic, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(ic, map);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        var viewBinding = new FirmwareFullImageMetadataBinding("full-image", binding.Value.Structures[0],
            [new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "value")],
            ["synthetic-evidence"]);
        var view = new FirmwareFullImageMetadataView("full-image", map, ["NT-SYNTHETIC"], [viewBinding],
            ["synthetic-evidence"]);
        var family = new FirmwareFamilyResolutionDefinition("synthetic-family", "1.0.0", new string('c', 64), [map],
            [binding.Value], [], [], null, [view]);
        var context = new CanonicalFullImageMetadataContext(family, view, "NT-SYNTHETIC", new string('b', 64));
        MetadataPlanEntry entry = new(context, viewBinding, binding);

        ArgumentException refusal = Assert.Throws<ArgumentException>(() => new MetadataPlanDefinition(
            [metadata.Entries[0], entry], metadata.SourceIdentity));

        Assert.StartsWith("One metadata plan cannot mix family or map resolutions.", refusal.Message,
            StringComparison.Ordinal);
    }

    /// <summary>Unknown write views and missing topology declarations fail with stable IC refusal codes.</summary>
    [Theory]
    [InlineData("topology", "compilation.context.topology-requirement-missing")]
    [InlineData("write-view", "compilation.context.write-view-unknown")]
    public void IcProofRefusesMissingDeclaredAuthority(string changedFact, string code)
    {
        CompiledComposition original = IcCompilationContractTestFixture.Runtime();
        IcPhysicalMapCompilationContext physical = (IcPhysicalMapCompilationContext)original.V2Details.Provenance.Context;
        IcPhysicalMapCompilationContext changed = new(physical.IcIdentity!, physical.ModeId, physical.MapId,
            physical.Geometry, physical.Banks, physical.TopologySelection,
            allowsConditionalProcessor: physical.AllowsConditionalProcessor,
            processorWriteViewIds: changedFact == "write-view" ? ["unknown-write-view"] : physical.ProcessorWriteViewIds,
            topologyRequirement: changedFact == "topology" ? null : physical.TopologyRequirement);
        CompiledComposition composition = IcCompilationContractTestFixture.Recontextualize(original, changed);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition,
                CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan()));

        Assert.Equal(code, refusal.Code);
    }

    /// <summary>Equal geometry cannot authorize a map captured with another metadata locator.</summary>
    [Fact]
    public void IcMetadataRefusesAnotherSnapshotWithEqualGeometry()
    {
        (CompiledComposition composition, FirmwareImageMap _) = IcCompilationContractTestFixture.Static();
        FirmwareImageMap foreign = IcCompilationContractTestFixture.Static(metadataStart: 1).Map;

        ArgumentException refusal = Assert.Throws<ArgumentException>(() =>
            IcCompilationContractTestFixture.Metadata(composition, foreign));

        Assert.Equal("imageMap", refusal.ParamName);
    }

    /// <summary>Local physical implementation context is absent from the public Application surface.</summary>
    [Fact]
    public void LocalPhysicalStateIsInternal()
    {
        Assert.Empty(typeof(MemoryLayoutBankRegion).GetMember("LocalPhysicalContext"));
        Assert.DoesNotContain(typeof(MemoryLayoutBankRegion).GetProperties(),
            static property => typeof(IPhysicalCompilationContext).IsAssignableFrom(property.PropertyType));
    }

    /// <summary>Metadata plan admission compares the context's member, workflow and topology requirement.</summary>
    [Theory]
    [InlineData("member")]
    [InlineData("mode")]
    [InlineData("topology")]
    public void IcMetadataPlanRefusesInapplicablePhysicalSelection(string changedFact)
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        IcCompilationIdentity original = composition.V2Details.Provenance.IcIdentity!;
        IcCompilationIdentity identity = new(original.ReceiptSha256, original.Tree, original.SourcePath, original.SourceH1,
            original.BindingId, original.RuleId, original.PlanId, original.NamingId, original.UnitH3, original.LayoutId,
            changedFact == "member" ? "other-member" : original.MemberId);
        IcPhysicalMapCompilationContext context = new(identity,
            changedFact == "mode" ? ExperienceIds.CtrlRamReplace : ExperienceIds.StandardMerge,
            "map", map.Geometry, [], changedFact == "topology"
                ? new TopologySelection(1, "one", TopologySelectionSource.Requested, "count") : null,
            topologyRequirement: changedFact == "topology" ? TopologyRequirement.RequireSingleChip() : map.Applicability.TopologyRequirement,
            metadataMap: map);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        MetadataPlanSourceIdentity source = MetadataPlanSourceIdentity.ForIcSource("synthetic", "1.0.0", identity);

        _ = Assert.Throws<ArgumentException>(() => MetadataPlanEntry.ForIcContext("metadata", "input", "input",
            context, map, binding, binding.Value.Structures[0],
            [new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "value")],
            [MetadataReferencePurpose.Inspection], [], source));
    }

    private static FirmwareFamilyResolutionDefinition Family(FirmwareImageMap map)
    {
        return new FirmwareFamilyResolutionDefinition("synthetic-family", "1.0.0", new string('c', 64), [map],
            map.MetadataSetBindings.Select(static binding => binding.Value));
    }

    private static CompiledComposition LegacyStatic(CompiledComposition source, FirmwareImageMap map, SourceEnvelopeExtent? envelope = null)
    {
        FirmwareFamilyResolutionDefinition family = Family(map);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolved = family.ResolveMap(
            new FirmwareMapResolutionInputs("NT-SYNTHETIC", source.V2Details.ExperienceId, 8, null,
                [new FirmwareArtifactPayload("input", new byte[8])])).ResolvedMap ??
            throw new InvalidOperationException("The synthetic map must resolve.");
        V2CompiledCompositionDetails original = source.V2Details;
        V2CompilationProvenance provenance = new(new ProfileBundleIdentity("synthetic", "1.0.0", new string('a', 64), "test"),
            new ProfileBundleEntryIdentity("profile", new string('b', 64)), new ResolvedMapV2CompilationContext(resolved, envelope),
            original.Provenance.Promotion, ["synthetic-evidence"], [], []);
        return CompiledComposition.CreateV2(source.Plan, new V2CompiledCompositionDetails(original.ProfileId,
            original.ProfileVersion, original.ExperienceId, original.CompositionKind, provenance,
            original.InputContract, original.RegionAccessContract, original.OutputNamingRequirement));
    }

}
