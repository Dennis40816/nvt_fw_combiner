using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionOutputNameResolverTests
{
    /// <summary>The public capability constructor rejects an incoherent executable identity.</summary>
    [Fact]
    public void ResolvedCapabilityRejectsIncoherentPublication()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition composition = CreateRuntimeComposition(fixture);
        CompiledComposition differentlyBound = composition.BindCapabilityFingerprint(
            "ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff");
        _ = Assert.Throws<InvalidOperationException>(() =>
            CreateAdmissionCapability(
                fixture,
                differentlyBound,
                CapabilityFingerprint,
                fixture.Plan.ResolutionToken));
        _ = Assert.Throws<ArgumentException>(() =>
            CreateAdmissionCapability(
                fixture,
                composition,
                composition.CompilationFingerprint,
                new ResolutionToken("different-capability-publication")));
    }

    /// <summary>An executable compilation cannot enter Preview or Build under unavailable authoring policy.</summary>
    [Fact]
    public void RunRequestRejectsUnavailableResolvedCapability()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition unbound = CreateRuntimeComposition(fixture);
        ResolvedCapability capability = CreateAdmissionCapability(
            fixture,
            unbound,
            CapabilityFingerprint,
            fixture.Plan.ResolutionToken,
            authoring: CapabilityAuthoringAvailability.Unavailable);
        CompiledComposition composition = capability.CompiledComposition;
        var inspection = new AcceptedOutputNamingInspection(
            capability.Identity.RouteId,
            composition.CompilationFingerprint,
            fixture.Plan,
            fixture.Snapshot);
        var admission = new OutputNamingAdmissionIdentity(
            capability.Identity.RouteId,
            composition.CompilationFingerprint,
            fixture.Plan.ResolutionToken,
            fixture.Snapshot.AuthoringRevision);

        _ = Assert.Throws<ArgumentException>(() => new CompositionRunRequest(
            "unavailable-capability",
            composition,
            [CreateInputBinding()],
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template,
            outputNamingInspection: inspection,
            outputNamingAdmission: admission,
            resolvedCapability: capability));
    }

    /// <summary>A capability-bound compilation cannot discard its current publication identity.</summary>
    [Fact]
    public void RunRequestRejectsMissingResolvedCapability()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition unbound = CreateRuntimeComposition(fixture);
        ResolvedCapability capability = CreateAdmissionCapability(
            fixture,
            unbound,
            CapabilityFingerprint,
            fixture.Plan.ResolutionToken);
        CompiledComposition composition = capability.CompiledComposition;
        var inspection = new AcceptedOutputNamingInspection(
            capability.Identity.RouteId,
            composition.CompilationFingerprint,
            fixture.Plan,
            fixture.Snapshot);
        var admission = new OutputNamingAdmissionIdentity(
            capability.Identity.RouteId,
            composition.CompilationFingerprint,
            fixture.Plan.ResolutionToken,
            fixture.Snapshot.AuthoringRevision);

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            new CompositionRunRequest(
                "missing-resolved-capability",
                composition,
                [CreateInputBinding()],
                CompiledOutputNamingRequirement.NormalFlashCodeV1Template,
                outputNamingInspection: inspection,
                outputNamingAdmission: admission));

        Assert.Equal("resolvedCapability", exception.ParamName);
    }

    /// <summary>Accepted normal-name inspection cannot run without current publication admission.</summary>
    [Fact]
    public void RunRequestRejectsMissingOutputNamingAdmission()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition composition = CreateRuntimeComposition(fixture);
        var inspection = new AcceptedOutputNamingInspection(
            new CapabilityRouteIdentity(
                "NT51929",
                "standard-merge",
                "none",
                "map").RouteId,
            composition.CompilationFingerprint,
            fixture.Plan,
            fixture.Snapshot);

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            new CompositionRunRequest(
                "missing-output-naming-admission",
                composition,
                [CreateInputBinding()],
                CompiledOutputNamingRequirement.NormalFlashCodeV1Template,
                outputNamingInspection: inspection));

        Assert.Equal("admission", exception.ParamName);
    }

    /// <summary>Capability route IC, workflow, and map are all compiled facts.</summary>
    [Theory]
    [InlineData("ic")]
    [InlineData("workflow")]
    [InlineData("map")]
    public void ResolvedCapabilityRejectsRouteDrift(string change)
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition composition = CreateRuntimeComposition(fixture);
        var route = new CapabilityRouteIdentity(
            change == "ic" ? "NT51928" : "NT51929",
            change == "workflow" ? "dp-replace" : "standard-merge",
            "none",
            change == "map" ? "other-map" : "map");

        _ = Assert.Throws<ArgumentException>(() =>
            CreateAdmissionCapability(
                fixture,
                composition,
                composition.CompilationFingerprint,
                fixture.Plan.ResolutionToken,
                route: route));
    }

    /// <summary>Internal test construction still requires a valid route, fingerprint, and exact plan entries.</summary>
    [Fact]
    public void AcceptedInspectionConstructorRejectsInvalidIdentityOrPlanEntries()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        _ = Assert.Throws<ArgumentException>(() =>
            new OutputNamingAdmissionIdentity(
                OutputNamingRouteId,
                "not-a-sha256",
                fixture.Plan.ResolutionToken,
                fixture.Snapshot.AuthoringRevision));

        ResolvedMetadataPlan independentlyResolvedPlan =
            fixture.Plan.Definition.Resolve(fixture.Plan.ResolutionToken);
        _ = Assert.Throws<ArgumentException>(() =>
            new AcceptedOutputNamingInspection(
                OutputNamingRouteId,
                CapabilityFingerprint,
                independentlyResolvedPlan,
                fixture.Snapshot));
    }

    /// <summary>The default value-type token cannot become publication or report identity.</summary>
    [Fact]
    public void DefaultResolutionTokenIsRejectedAtEveryAdmissionBoundary()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition composition = CreateRuntimeComposition(fixture);

        _ = Assert.Throws<ArgumentException>(() =>
            fixture.Plan.Definition.Resolve(default));
        _ = Assert.Throws<ArgumentException>(() =>
            new ResolvedMetadataPlan(
                fixture.Plan.Definition,
                default));
        _ = Assert.Throws<ArgumentException>(() =>
            default(ResolutionToken).ToString());
        _ = Assert.Throws<ArgumentException>(() =>
            CreateAdmissionCapability(
                fixture,
                composition,
                composition.CompilationFingerprint,
                default));
        _ = Assert.Throws<ArgumentException>(() =>
            new OutputNamingAdmissionIdentity(
                OutputNamingRouteId,
                composition.CompilationFingerprint,
                default,
                fixture.Snapshot.AuthoringRevision));
        _ = Assert.ThrowsAny<ArgumentException>(() =>
            new OutputNamingAdmissionSummary(
                OutputNamingRouteId,
                composition.CompilationFingerprint,
                resolutionToken: null!,
                fixture.Snapshot.AuthoringRevision));
    }

    /// <summary>Catalog and resolved publication reject missing, repurposed, or rebound naming metadata.</summary>
    [Fact]
    public void CapabilityPublicationRejectsMetadataPlanAuthorityDrift()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition composition = CreateRuntimeComposition(fixture);
        ResolvedMetadataPlan emptyPlan = MetadataPlanDefinition.Empty.Resolve(
            fixture.Plan.ResolutionToken);
        _ = Assert.Throws<ArgumentException>(() =>
            CreateAdmissionDefinition(
                composition,
                MetadataPlanDefinition.Empty));
        _ = Assert.Throws<ArgumentException>(() =>
            CreateAdmissionCapability(
                fixture,
                composition,
                composition.CompilationFingerprint,
                fixture.Plan.ResolutionToken,
                emptyPlan));

        MetadataPlanEntry dpcmi = fixture.Plan.Definition.Entries.Single(entry =>
            entry.BindingId == "dpcmi-naming");
        MetadataPlanEntry firmwareConfig =
            fixture.Plan.Definition.Entries.Single(entry =>
                entry.BindingId == "firmware-config-general-parameters-naming");
        MetadataPlanMapSource.FamilyMap dpcmiSource =
            Assert.IsType<MetadataPlanMapSource.FamilyMap>(dpcmi.MapSource);
        MetadataPlanMapSource.FamilyMap configSource =
            Assert.IsType<MetadataPlanMapSource.FamilyMap>(firmwareConfig.MapSource);
        var repurposedDpcmi = new MetadataPlanEntry(
            dpcmi.BindingId,
            dpcmi.SpaceId,
            dpcmi.SlotId,
            dpcmiSource.Family,
            dpcmiSource.ResolvedMap,
            dpcmi.MetadataSetBinding,
            dpcmi.StructureDefinition,
            dpcmi.TargetReferences,
            [MetadataReferencePurpose.Inspection],
            dpcmi.EvidenceRefs);
        var reboundDpcmi = new MetadataPlanEntry(
            dpcmi.BindingId,
            firmwareConfig.SpaceId,
            firmwareConfig.SlotId,
            configSource.Family,
            configSource.ResolvedMap,
            firmwareConfig.MetadataSetBinding,
            firmwareConfig.StructureDefinition,
            firmwareConfig.TargetReferences,
            [MetadataReferencePurpose.OutputNaming],
            firmwareConfig.EvidenceRefs);

        foreach (MetadataPlanEntry invalidDpcmi in
                 new[] { repurposedDpcmi, reboundDpcmi })
        {
            var definition = new MetadataPlanDefinition(
                [invalidDpcmi, firmwareConfig]);
            _ = Assert.Throws<ArgumentException>(() =>
                CreateAdmissionDefinition(
                    composition,
                    definition));
            _ = Assert.Throws<ArgumentException>(() =>
                CreateAdmissionCapability(
                    fixture,
                    composition,
                    composition.CompilationFingerprint,
                    fixture.Plan.ResolutionToken,
                    definition.Resolve(fixture.Plan.ResolutionToken)));
        }
    }

    private static ResolvedCapability CreateAdmissionCapability(
        InspectionFixture fixture,
        CompiledComposition composition,
        string capabilityFingerprint,
        ResolutionToken capabilityResolutionToken,
        ResolvedMetadataPlan? metadataPlan = null,
        CapabilityRouteIdentity? route = null,
        CapabilityAuthoringAvailability authoring =
            CapabilityAuthoringAvailability.Available)
    {
        route ??= new CapabilityRouteIdentity(
                "NT51929",
                "standard-merge",
                "none",
                "map");
        return new ResolvedCapability(
            route,
            capabilityFingerprint,
            composition,
            Decision(
                "authoring",
                authoring),
            Decision(
                "publication",
                CapabilityPublicationStatus.Supported),
            Decision(
                "evidence",
                CapabilityEvidenceStatus.ContractOnly),
            metadataPlan ?? fixture.Plan,
            capabilityResolutionToken);

        PinnedCapabilityDecision<TValue> Decision<TValue>(
            string decisionId,
            TValue value)
            where TValue : struct, Enum
        {
            return new PinnedCapabilityDecision<TValue>(
                decisionId,
                route.RouteId,
                capabilityFingerprint,
                value,
                "synthetic-output-naming");
        }
    }

    private static CanonicalCapabilityDefinition CreateAdmissionDefinition(
        CompiledComposition composition,
        MetadataPlanDefinition metadataPlan)
    {
        var route = new CapabilityRouteIdentity(
            "NT51929",
            "standard-merge",
            "none",
            "map");
        string fingerprint = composition.CompilationFingerprint;
        return new CanonicalCapabilityDefinition(
            route,
            fingerprint,
            composition,
            Decision(
                "authoring",
                CapabilityAuthoringAvailability.Available),
            Decision(
                "publication",
                CapabilityPublicationStatus.Supported),
            Decision(
                "evidence",
                CapabilityEvidenceStatus.ContractOnly),
            metadataPlan);

        PinnedCapabilityDecision<TValue> Decision<TValue>(
            string decisionId,
            TValue value)
            where TValue : struct, Enum
        {
            return new PinnedCapabilityDecision<TValue>(
                decisionId,
                route.RouteId,
                fingerprint,
                value,
                "synthetic-output-naming");
        }
    }
}
