// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares retained IC resolver facts with independently compiled V2 contexts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Single and cascade Replace retain V2 map facts and the original IC compilation identity.</summary>
        [Theory]
        [InlineData("nt51927-ctrlram-fw141-single-full-flash")]
        [InlineData("nt51927-ctrlram-fw140-threechip-full-flash")]
        public void CtrlRamResolvedMapProvenanceMatchesV2(string mapId)
        {
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route =>
                route.Identity.IcId == "NT51927" && route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                route.Identity.MapVariant == mapId).Identity;
            IcRuleInventoryRoute inventory = IcRuleRouteComparisonFixture.LoadRoutes().First(route => route.RouteId == identity.RouteId);

            IcRuleRouteComparisonResult result = Comparison.CompareSelection(Comparison.Products.Catalog, identity, inventory,
                Assert.Single(inventory.Selections), compareComposition: true);

            Assert.True(result.Status == "PASS", result.Detail);
        }

        /// <summary>AB Replace retains its V2 layout map and each selected bank's V2 local map.</summary>
        [Fact]
        public void CtrlRamBankResolvedMapProvenanceMatchesV2()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51919", "2-8-ic");

            IcRuleRouteComparisonResult result = Comparison.CompareBankReplace(Comparison.Products.Catalog, identity, rule, compareComposition: true);

            Assert.True(result.Status == "PASS", result.Detail);
        }
    }

    private static void AddCtrlRamMapProvenanceDifferences(CompiledComposition expected, CompiledComposition actual,
        List<PlanDifference> differences)
    {
        if (expected.V2Details.ExperienceId != ExperienceIds.CtrlRamReplace)
        {
            return;
        }
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap left = expected.V2Details.Provenance.ResolvedMap;
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap right = actual.V2Details.Provenance.ResolvedMap;
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context);
        Assert.Same(context.ResolvedMap, right);
        Assert.Same(context.MetadataMap, right.ImageMap);
        Assert.Same(context, actual.V2Details.Provenance.PhysicalContext);
        Assert.Same(context.IcIdentity, actual.V2Details.Provenance.IcIdentity);
        _ = Assert.Throws<InvalidOperationException>(() => context.FamilyContentHash);
        (string Field, object? Expected, object? Actual)[] fields =
        [
            ("ResolvedMap.FamilyId", left.FamilyId, right.FamilyId),
            ("ResolvedMap.FamilyVersion", left.FamilyVersion, right.FamilyVersion),
            ("ResolvedMap.FamilyRelationships", left.FamilyRelationships, right.FamilyRelationships),
            ("ResolvedMap.MemberId", left.MemberId, right.MemberId),
            ("ResolvedMap.ModeId", left.ModeId, right.ModeId),
            ("ResolvedMap.ImageMap", left.ImageMap, right.ImageMap),
            ("ResolvedMap.CapacityBytes", left.CapacityBytes, right.CapacityBytes),
            ("ResolvedMap.TopologySelection", left.TopologySelection, right.TopologySelection),
            ("ResolvedMap.ArtifactIdentities", left.ArtifactIdentities, right.ArtifactIdentities),
            ("ResolvedMap.ResolvedMetadataStructures", left.ResolvedMetadataStructures, right.ResolvedMetadataStructures),
            ("ResolvedMap.PredicateOutcomes", left.PredicateOutcomes, right.PredicateOutcomes),
            ("ResolvedMap.NvtEndFlagResolution", left.NvtEndFlagResolution, right.NvtEndFlagResolution),
            ("ResolvedMap.CommonFirmwareVersion", left.CommonFirmwareVersion, right.CommonFirmwareVersion),
            ("ResolvedMap.DisplayName", left.DisplayName, right.DisplayName),
        ];
        foreach ((string field, object? expectedValue, object? actualValue) in fields)
        {
            differences.AddRange(field == "ResolvedMap.NvtEndFlagResolution"
                ? IcMetadataComparisonFixture.CompareEndFlagReadRevision(left.ImageMap.MapId, left.NvtEndFlagResolution,
                    right.NvtEndFlagResolution, field)
                : IcContractStructuralComparer.AllDifferences(expectedValue, actualValue, field));
        }
        AddIcPhysicalFingerprintDifferences(actual, context, differences);
    }

    private static void AddIcPhysicalFingerprintDifferences(CompiledComposition composition, IcPhysicalMapCompilationContext context,
        List<PlanDifference> differences)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        V2CompilationProvenance provenance = details.Provenance;
        IcCompilationIdentity identity = Assert.IsType<IcCompilationIdentity>(provenance.IcIdentity);
        IcPhysicalMapCompilationContext original = new(identity, details.ExperienceId, context.MapId, context.Geometry, context.Banks,
            context.TopologySelection, context.SourceEnvelope, context.AllowsConditionalProcessor, context.ProcessorWriteViewIds,
            bankReference: context.BankReference as IcReferenceBankCompilationContext,
            topologyRequirement: context.TopologyRequirement, nvtEndFlagResolution: context.NvtEndFlagResolution,
            resolvedMetadataStructures: context.ResolvedMetadataStructures, displayName: context.DisplayName,
            metadataMap: context.MetadataMap, capturedArtifacts: context.CapturedArtifacts);
        V2CompilationProvenance originalProvenance = new(identity, original, provenance.Promotion,
            provenance.ProfileEvidenceRefs, provenance.ValidationRequirements, provenance.RequiredCapabilities);
        V2CompiledCompositionDetails originalDetails = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
            details.CompositionKind, originalProvenance, details.InputContract, details.RegionAccessContract,
            details.OutputNamingRequirement, details.IcNumberInputMode, additionalDeliveries: details.AdditionalDeliveries, ab: details.Ab);
        CompiledComposition originalComposition = V2CompositionPlanCompiler.MaterializeComposition(composition.Plan, originalDetails,
            composition.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable);
        originalComposition = composition.Eligibility == CompiledCompositionEligibility.InputInspectionOnly
            ? originalComposition.RestrictToInputInspection() : originalComposition;
        CompiledComposition comparable = composition.CapabilityFingerprint is { } fingerprint
            ? originalComposition.BindCapabilityFingerprint(fingerprint) : originalComposition;
        string capability = composition.CapabilityFingerprint ?? identity.UnitH3;

        _ = Assert.Throws<InvalidOperationException>(() => originalProvenance.ResolvedMap);
        differences.AddRange(IcContractStructuralComparer.AllDifferences(comparable.CompilationFingerprint,
            composition.CompilationFingerprint, "CompilationFingerprint"));
        differences.AddRange(IcContractStructuralComparer.AllDifferences(
            originalComposition.BindCapabilityFingerprint(capability).CompilationFingerprint,
            composition.BindCapabilityFingerprint(capability).CompilationFingerprint, "ReboundCompilationFingerprint"));
    }
}
