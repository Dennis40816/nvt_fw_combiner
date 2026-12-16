// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains route evidence while disclosing the selected LDC execution scope.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group06
    {

        /// <summary>Read-only metadata with no LDC selection keeps the contract's existing default.</summary>
        [Theory]
        [InlineData("nt51951-standard-merge-256k", 0x40000)]
        [InlineData(LdcStandard512Layout, 0x80000)]
        [InlineData(LdcStandard1024Layout, 0x100000)]
        public void LdcMetadataDefaultKeepsNoLdcSelection(string layout, long capacity)
        {
            ArgumentNullException.ThrowIfNull(layout);
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            CanonicalCompiledRoute compiled = compiler.CompileMapBoundPublication(identity, capacity, [],
                null, layout, null, declarationOnly: true).Require();

            CanonicalCompiledRoute explicitDefault = compiler.CompileMapBoundPublication(identity, capacity, [],
                ["dp-input", "tp-input"], layout, null, declarationOnly: true).Require();

            Assert.Equal(CompiledComposition.FingerprintRulePlan(explicitDefault.Composition.Plan),
                CompiledComposition.FingerprintRulePlan(compiled.Composition.Plan));
            Assert.Equivalent(IcStaticRoutePublicationTests.MetadataValues(explicitDefault.MetadataPlan),
                IcStaticRoutePublicationTests.MetadataValues(compiled.MetadataPlan), strict: true);
            Assert.Equal(explicitDefault.CapabilityFingerprint, compiled.CapabilityFingerprint);
            Assert.Equal(explicitDefault.Composition.CompilationFingerprint, compiled.Composition.CompilationFingerprint);
            Assert.DoesNotContain(compiled.Composition.V2Details.InputContract.Slots, static slot => slot.Role == "ldc");
            Assert.Empty(Assert.Single(compiled.Composition.V2Details.InputContract.SelectionGroups).SelectedSlotIds);
        }

        /// <summary>Selected LDC stays unverified across report persistence without rewriting no-LDC route evidence.</summary>
        [Theory]
        [InlineData(false, CapabilityEvidenceStatus.DirectGolden, "verified")]
        [InlineData(true, CapabilityEvidenceStatus.ContractOnly, "unverified")]
        public void LdcExecutionDisclosureRetainsExistingRouteEvidence(bool includeLdc, CapabilityEvidenceStatus evidence, string status)
        {
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", LdcStandard512Layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);
            string[] slots = includeLdc ? ["dp-input", "tp-input", "ldc-input"] : ["dp-input", "tp-input"];
            CanonicalCompiledRoute compiled = compiler.CompileMapBoundPublication(identity, 0x80000, [],
                slots, LdcStandard512Layout, null, declarationOnly: true).Require();
            CanonicalDynamicRoute definition = Comparison.Products.DynamicSource.CreateCatalogBindings().Require()
                .CreateDynamicRouteResolver()(identity);
            CanonicalCapabilityPolicyRoute policy = Assert.Single(Comparison.Products.Policy.Routes, row => row.Identity == identity);
            CanonicalDynamicCapabilityDefinition bound = new(identity, definition.CapabilityFingerprint, definition.CompilationContract,
                policy.Authoring, policy.Publication, policy.Evidence, memoryLayoutContext: definition.MemoryLayoutContext);
            ResolvedCapabilityRoute route = new(bound, new ResolutionToken("ldc-disclosure"));
            ResolvedCapability capability = route.BindCompilation(compiled.Composition, compiled.MetadataPlan);

            CapabilityRunSummary summary = Assert.IsType<CapabilityRunSummary>(CapabilityRunSummary.FromResolvedCapability(capability));
            string json = JsonSerializer.Serialize(summary, CapabilityRunReportJsonContext.Default.CapabilityRunSummary);
            CapabilityRunSummary restored = Assert.IsType<CapabilityRunSummary>(
                JsonSerializer.Deserialize(json, CapabilityRunReportJsonContext.Default.CapabilityRunSummary));

            Assert.Equal(CapabilityEvidenceStatus.DirectGolden, capability.Evidence.Value);
            Assert.Equal(evidence, summary.Evidence);
            Assert.Equal(status, summary.VerificationStatus);
            Assert.Equal(summary.Evidence, restored.Evidence);
            Assert.Equal(status, restored.VerificationStatus);
            Assert.Equal(evidence, CapabilityAdmissionSnapshot.FromResolvedCapability(capability, new AuthoringRevision(1)).EvidenceStatus);
        }

        /// <summary>The selected-LDC disclosure leaves every other route's published verification unchanged.</summary>
        [Theory]
        [InlineData("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", CapabilityEvidenceStatus.SyntheticOracle)]
        [InlineData("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", CapabilityEvidenceStatus.SyntheticOracle)]
        [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", CapabilityEvidenceStatus.SyntheticOracle)]
        [InlineData("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", CapabilityEvidenceStatus.SyntheticOracle)]
        [InlineData("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", CapabilityEvidenceStatus.DirectGolden)]
        public void LdcDisclosureKeepsOtherRoutesVerified(string routeId, CapabilityEvidenceStatus evidence)
        {
            CanonicalCapabilityPolicyRoute policy = Assert.Single(
                Comparison.Products.Policy.Routes, row => StringComparer.Ordinal.Equals(row.Identity.RouteId, routeId));

            Assert.Equal(evidence, policy.Evidence.Value);
            Assert.False(CapabilityWorkflowReadinessProjector.IsUnverified(policy.Evidence.Value));
            Assert.Equal("verified", CapabilityWorkflowReadinessProjector.GetVerificationStatus(policy.Evidence.Value));
        }
    }
}
