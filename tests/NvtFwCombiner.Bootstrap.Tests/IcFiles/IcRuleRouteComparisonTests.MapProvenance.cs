// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>IC runtime Replace retains the same resolved physical facts as the independent V2 compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Single and cascade references retain complete map provenance and the original IC fingerprint format.</summary>
    [Theory]
    [InlineData("nt51927-ctrlram-fw141-single-full-flash")]
    [InlineData("nt51927-ctrlram-fw141-single-tp-work-212k")]
    [InlineData("nt51927-ctrlram-fw140-threechip-full-flash")]
    [InlineData("nt51927-ctrlram-fw140-threechip-tp-work-212k")]
    public void CtrlRamResolvedMapProvenanceMatchesV2(string mapId)
    {
        CapabilityRouteIdentity identity = products.Policy.Routes.First(route =>
            route.Identity.IcId == "NT51927" && route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
            route.Identity.MapVariant == mapId).Identity;
        IcRuleInventoryRoute inventory = IcRuleRouteComparisonFixture.LoadRoutes().First(route => route.RouteId == identity.RouteId);

        IcRuleRouteComparisonResult result = CompareSelection(products.Catalog, identity, inventory,
            Assert.Single(inventory.Selections), compareComposition: true);

        Assert.True(result.Status == "PASS", result.Detail);
    }

    private static void AddCtrlRamMapProvenanceDifferences(CompiledComposition expected, CompiledComposition actual,
        List<PlanDifference> differences)
    {
        if (expected.V2Details.ExperienceId != ExperienceIds.CtrlRamReplace ||
            expected.V2Details.Provenance.Context is not RuntimeReferenceReplaceV2CompilationContext)
        {
            return;
        }
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap left = expected.V2Details.Provenance.ResolvedMap;
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap right = actual.V2Details.Provenance.ResolvedMap;
        _ = Assert.IsType<RuntimeReferenceReplaceV2CompilationContext>(actual.V2Details.Provenance.Context);
        Assert.Same(actual.V2Details.Provenance.Context.IcIdentity, actual.V2Details.Provenance.IcIdentity);
        _ = Assert.Throws<InvalidOperationException>(() => actual.V2Details.Provenance.Context.FamilyContentHash);
        Assert.Same(right.ImageMap.Geometry, actual.V2Details.Provenance.PhysicalContext.Geometry);
        (string Field, object? Expected, object? Actual)[] fields =
        [
            ("ResolvedMap.MemberId", left.MemberId, right.MemberId),
            ("ResolvedMap.ModeId", left.ModeId, right.ModeId),
            ("ResolvedMap.MapId", left.ImageMap.MapId, right.ImageMap.MapId),
            ("ResolvedMap.Geometry", left.ImageMap.Geometry, right.ImageMap.Geometry),
            ("ResolvedMap.Applicability", left.ImageMap.Applicability, right.ImageMap.Applicability),
            ("ResolvedMap.CoveragePolicy", left.ImageMap.CoveragePolicy, right.ImageMap.CoveragePolicy),
            ("ResolvedMap.EvidenceRefs", left.ImageMap.EvidenceRefs, right.ImageMap.EvidenceRefs),
            ("ResolvedMap.CapacityBytes", left.CapacityBytes, right.CapacityBytes),
            ("ResolvedMap.TopologySelection", left.TopologySelection, right.TopologySelection),
            ("ResolvedMap.ArtifactIdentities", left.ArtifactIdentities, right.ArtifactIdentities),
            ("ResolvedMap.ResolvedMetadataStructures", left.ResolvedMetadataStructures, right.ResolvedMetadataStructures),
            ("ResolvedMap.NvtEndFlagResolution", left.NvtEndFlagResolution, right.NvtEndFlagResolution),
            ("ResolvedMap.CommonFirmwareVersion", left.CommonFirmwareVersion, right.CommonFirmwareVersion),
            ("ResolvedMap.DisplayName", left.DisplayName, right.DisplayName),
        ];
        foreach ((string field, object? expectedValue, object? actualValue) in fields)
        {
            differences.AddRange(IcContractStructuralComparer.AllDifferences(expectedValue, actualValue, field));
        }
        AssertIcPhysicalFingerprintUnchanged(actual);
    }

    private static void AssertIcPhysicalFingerprintUnchanged(CompiledComposition composition)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        V2CompilationProvenance provenance = details.Provenance;
        RuntimeReferenceReplaceV2CompilationContext context = Assert.IsType<RuntimeReferenceReplaceV2CompilationContext>(provenance.Context);
        IcCompilationIdentity identity = Assert.IsType<IcCompilationIdentity>(provenance.IcIdentity);
        IcPhysicalMapCompilationContext original = new(identity, details.ExperienceId, context.MapId, context.Geometry, [],
            context.TopologySelection, context.SourceEnvelope, context.AllowsConditionalProcessor, context.ProcessorWriteViewIds,
            topologyRequirement: context.TopologyRequirement, nvtEndFlagResolution: context.NvtEndFlagResolution,
            resolvedMetadataStructures: context.ResolvedMetadataStructures, displayName: context.DisplayName,
            metadataMap: context.ResolvedMap.ImageMap,
            capturedArtifacts: context.ResolvedMap.ArtifactIdentities);
        V2CompilationProvenance originalProvenance = new(identity, original, provenance.Promotion,
            provenance.ProfileEvidenceRefs, provenance.ValidationRequirements, provenance.RequiredCapabilities);
        V2CompiledCompositionDetails originalDetails = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
            details.CompositionKind, originalProvenance, details.InputContract, details.RegionAccessContract,
            details.OutputNamingRequirement, details.IcNumberInputMode, additionalDeliveries: details.AdditionalDeliveries, ab: details.Ab);
        CompiledComposition originalComposition = V2CompositionPlanCompiler.MaterializeComposition(composition.Plan, originalDetails,
            composition.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable);
        CompiledComposition comparable = composition.CapabilityFingerprint is { } fingerprint
            ? originalComposition.BindCapabilityFingerprint(fingerprint) : originalComposition;
        string capability = composition.CapabilityFingerprint ?? identity.UnitH3;

        Assert.Equal(comparable.CompilationFingerprint, composition.CompilationFingerprint);
        Assert.Equal(originalComposition.BindCapabilityFingerprint(capability).CompilationFingerprint,
            composition.BindCapabilityFingerprint(capability).CompilationFingerprint);
    }
}
