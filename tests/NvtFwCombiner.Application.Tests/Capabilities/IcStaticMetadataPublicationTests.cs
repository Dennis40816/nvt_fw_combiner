// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Static IC routes materialize complete composition, metadata and delivery declarations.</summary>
public sealed class IcStaticMetadataPublicationTests
{
    /// <summary>Both static workflows publish canonical metadata and retain every compiled additional delivery.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, 0)]
    [InlineData(ExperienceIds.AbMerge, 1)]
    public void IcStaticRouteMaterializesCompleteCanonicalProduct(string workflow, int deliveryCount)
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static(workflow);
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(composition, map);
        CapabilityCatalogLoadResult result = Materialize(composition, metadata);

        CanonicalCapabilityDefinition definition = Assert.Single(result.Candidate!.Definitions);
        MetadataInspectionSnapshot inspection = FirmwareMetadataInspector.Inspect(
            metadata.Resolve(new ResolutionToken("synthetic:static")), [new FirmwareArtifactPayload("input", new byte[8])]);

        Assert.True(result.Succeeded);
        Assert.Same(composition.Plan, definition.CompiledComposition.Plan);
        Assert.Same(metadata, definition.MetadataPlan);
        Assert.Equal(deliveryCount, definition.CompiledComposition.V2Details.AdditionalDeliveries.Count);
        Assert.Equal(MetadataInspectionState.Value, Assert.Single(inspection.Results).State);
    }

    /// <summary>The AB A-bank delivery uses the exact retained range and accepted naming provenance.</summary>
    [Fact]
    public void IcAbAdditionalDeliveryRetainsExactRangeAndNamingTokens()
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Static(ExperienceIds.AbMerge).Composition;
        OutputNamingSummary naming = NamingWithIc("SYNTHETIC");

        CompositionAdditionalDeliveryPlan delivery = Assert.IsType<CompositionAdditionalDeliveryPlan>(
            CompositionAdditionalDeliveryPlanner.TryCreate(composition, naming, CompiledAdditionalDelivery.AbAFlashCodeKind));

        Assert.Equal(new ByteRange(0, 4), delivery.SourceRange);
        Assert.Equal("SYNTHETIC_A.bin", delivery.FileName);
    }

    /// <summary>Path syntax introduced by an accepted token is rejected after template expansion.</summary>
    [Theory]
    [InlineData("folder/NT51950")]
    [InlineData("NT:51950")]
    public void AdditionalDeliveryRejectsRenderedPathSyntax(string token)
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Static(ExperienceIds.AbMerge).Composition;
        OutputNamingSummary naming = NamingWithIc(token);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            CompositionAdditionalDeliveryPlanner.TryCreate(composition, naming, CompiledAdditionalDelivery.AbAFlashCodeKind));

        Assert.Equal("Compiled delivery 'ab-a-flashcode' did not render one plain filename.", error.Message);
    }

    /// <summary>The rendered suggestion has a different admission policy from the caller override.</summary>
    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("output\t1.bin")]
    public void AdditionalDeliveryRetainsRenderedDotNamesAndTabs(string token)
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Static(
            ExperienceIds.AbMerge, deliveryTemplate: "{ic}").Composition;
        OutputNamingSummary naming = NamingWithIc(token);

        // V0 pins current behavior; owner decides the union in V1.
        CompositionAdditionalDeliveryPlan delivery = Assert.IsType<CompositionAdditionalDeliveryPlan>(
            CompositionAdditionalDeliveryPlanner.TryCreate(composition, naming, CompiledAdditionalDelivery.AbAFlashCodeKind));
        Assert.Equal(token, delivery.FileName);
    }

    /// <summary>Publication refuses metadata captured from another admitted source snapshot.</summary>
    [Fact]
    public void IcStaticRouteRefusesForeignMetadataSnapshotWithSourceInvalidCode()
    {
        (CompiledComposition composition, FirmwareImageMap _) = IcCompilationContractTestFixture.Static();
        (CompiledComposition foreign, FirmwareImageMap map) = IcCompilationContractTestFixture.Static(receipt: 'b');
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(foreign, map);

        CapabilityCatalogLoadResult result = Materialize(composition, metadata);

        Assert.False(result.Succeeded);
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, Assert.Single(result.Issues).Code);
    }

    /// <summary>Map admission uses declared map identity and complete geometry.</summary>
    [Fact]
    public void IcMetadataEntryRefusesWrongMap()
    {
        (CompiledComposition composition, FirmwareImageMap _) = IcCompilationContractTestFixture.Static();
        FirmwareImageMap foreign = IcCompilationContractTestFixture.Static(mapId: "foreign-map").Map;

        _ = Assert.Throws<ArgumentException>(() => IcCompilationContractTestFixture.Metadata(composition, foreign));
    }

    /// <summary>An equal-named metadata set from another map object cannot replace the canonical binding.</summary>
    [Fact]
    public void IcMetadataEntryRefusesForeignMetadataSetBinding()
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        FirmwareMapFactBinding<FirmwareMetadataSet> foreign = IcCompilationContractTestFixture.Static().Map.MetadataSetBindings[0];
        IcPhysicalMapCompilationContext context = (IcPhysicalMapCompilationContext)composition.V2Details.Provenance.Context;

        ArgumentException refusal = Assert.Throws<ArgumentException>(() => MetadataPlanEntry.ForIcContext("metadata", "input", "input",
            context, map, foreign, foreign.Value.Structures[0],
            [new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "value")],
            [MetadataReferencePurpose.Inspection], [], MetadataPlanSourceIdentity.ForIcSource(
                composition.V2Details.ProfileId, composition.V2Details.ProfileVersion, context.IcIdentity!)));

        Assert.Equal("metadataSetBinding", refusal.ParamName);
    }

    /// <summary>Static map mismatch retains the catalog's existing typed source-invalid refusal.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    public void IcStaticRouteRefusesWrongPublishedMapWithSourceInvalidCode(string workflow)
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static(workflow);
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(composition, map);

        CapabilityCatalogLoadResult result = Materialize(composition, metadata, "foreign-map");

        Assert.False(result.Succeeded);
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, Assert.Single(result.Issues).Code);
    }

    /// <summary>A metadata producer from another receipt cannot be attached to the compiled IC context.</summary>
    [Fact]
    public void IcMetadataEntryRefusesForeignProducerSnapshot()
    {
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static();
        IcPhysicalMapCompilationContext context = (IcPhysicalMapCompilationContext)composition.V2Details.Provenance.Context;
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        MetadataPlanSourceIdentity foreign = MetadataPlanSourceIdentity.ForIcSource(
            composition.V2Details.ProfileId, composition.V2Details.ProfileVersion,
            IcCompilationContractTestFixture.Identity(receipt: 'b'));

        ArgumentException refusal = Assert.Throws<ArgumentException>(() => MetadataPlanEntry.ForIcContext(
            "metadata", "input", "input", context, map, binding, binding.Value.Structures[0],
            [new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "value")],
            [MetadataReferencePurpose.Inspection], [], foreign));

        Assert.Equal("sourceIdentity", refusal.ParamName);
    }

    private static OutputNamingSummary NamingWithIc(string token)
    {
        return new("synthetic", "synthetic.bin", "synthetic.bin", "synthetic.bin", false,
            "synthetic", DateTimeOffset.UnixEpoch,
            [new OutputNamingTokenSummary("ic", token, true, null, null, "synthetic")]);
    }

    private static CapabilityCatalogLoadResult Materialize(CompiledComposition composition, MetadataPlanDefinition metadata, string? publishedMapId = null)
    {
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(composition, mapId: publishedMapId);
        CanonicalCapabilityPolicyRoute policy = new(route.Identity, route.CapabilityFingerprint,
            route.Authoring, route.Publication, route.Evidence);
        CanonicalCapabilityCatalogSource source = new(new BuiltInFirmwareCatalogBindings(
            () => new("synthetic", "1.0.0", new string('a', 64), [policy]),
            static _ => false,
            _ => new CanonicalCompiledRoute(route.CapabilityFingerprint, composition, metadata),
            static () => static _ => throw new InvalidOperationException("No dynamic route in this synthetic source."),
            static (_, _) => CanonicalCapabilityDisclosure.Empty,
            static () => [],
            static _ => { }));
        return source.Load(TestContext.Current.CancellationToken);
    }
}
