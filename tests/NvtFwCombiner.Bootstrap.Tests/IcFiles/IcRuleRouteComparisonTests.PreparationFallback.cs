// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Bundles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises preparation fallback through concrete V2 runtime reference requests.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Both map rejection kinds reach the runtime compiler and retain the shared V2 preparation report.</summary>
        [Theory]
        [InlineData(true, FirmwareMapResolutionRejectionKind.AmbiguousMaps)]
        [InlineData(false, FirmwareMapResolutionRejectionKind.NoMatchingMap)]
        public void RuntimeReferenceMapRejectionsUseV2PreparationFallback(bool validMetadata,
            FirmwareMapResolutionRejectionKind rejectionKind)
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            (_, IcRuleSelection selection, IcRuleCompileRequest seed) =
                Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            SelectedBuiltInBundleEvidence evidence = BuiltInV2BundleRegistry.GetSelectedBundleEvidence(definition.Route.BundleId);
            TrustedCompositionProfileCatalogEntry original = Assert.IsType<TrustedCompositionProfileCatalogEntry>(
                evidence.Catalog.SelectProfile(definition.Route.ProfileId, definition.Route.ProfileVersion, out IReadOnlyList<CompositionIssue> selectionIssues));
            TrustedFirmwareFamilyDocumentEntry familySource = Assert.Single(evidence.Projection.Families,
                item => item.Identity.EntryId == original.Family.Identity.EntryId);
            TrustedCompositionProfileDocumentEntry profileSource = Assert.Single(evidence.Projection.Profiles,
                item => item.Identity.EntryId == original.Identity.EntryId);
            JsonObject family = Assert.IsType<JsonObject>(JsonNode.Parse(familySource.Document.GetRawText()));
            JsonObject profile = Assert.IsType<JsonObject>(JsonNode.Parse(profileSource.Document.GetRawText()));
            JsonArray maps = Assert.IsType<JsonArray>(family["imageMaps"]);
            JsonObject alternate = Assert.IsType<JsonObject>(Assert.Single(maps,
                map => map?["mapId"]?.GetValue<string>() == identity.MapVariant)?.DeepClone());
            alternate["mapId"] = "preparation-alternate";
            maps.Add(alternate);
            Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(profile["mapBinding"])["mapIds"]).Add("preparation-alternate");
            using JsonDocument familyDocument = JsonDocument.Parse(family.ToJsonString());
            using JsonDocument profileDocument = JsonDocument.Parse(profile.ToJsonString());
            // These in-memory semantic fixtures reuse identities; package hash admission is outside this test.
            TrustedProfileBundleCatalog catalog = TrustedProfileBundleCatalogFactory.Create(evidence.Catalog.ManifestSha256,
                evidence.Catalog.BundleIdentity, [(original.Family.Identity, familyDocument.RootElement)],
                [(original.Identity, profileDocument.RootElement)], BuiltInCanonicalMetadataDefinitionResolver.Instance);
            TrustedCompositionProfileCatalogEntry selected = Assert.IsType<TrustedCompositionProfileCatalogEntry>(
                catalog.SelectProfile(definition.Route.ProfileId, definition.Route.ProfileVersion, out _));
            Assert.True(TryBuildReference(original.Family.Family, definition.Map, checked((int)seed.Inputs[0].Length),
                selection.Facts, out byte[] reference, out string blocker), blocker);
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("reference-base",
                validMetadata ? reference : new byte[reference.Length])];
            TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
            V2RuntimeReferenceReplaceCompileRequest request = new(
                [.. seed.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length))],
                seed.Mappings, processorProtocolPlan: Assert.Single(seed.Processors.Values).Protocol);

            bool prepared = V2CompositionPreparationService.PreparedCompilation.TryCreate(catalog, selected,
                new FirmwareMapResolutionInputs(identity.IcId, identity.WorkflowId, reference.Length, topology, captures),
                out V2CompositionPreparationService.PreparedCompilation? preparation,
                out FirmwareMapResolutionResult? mapResolution, out IReadOnlyList<CompositionIssue> preparationIssues);
            V2CompositionPlanCompileResult actual = catalog.CompileRuntimeReferenceReplace(definition.Route.ProfileId,
                definition.Route.ProfileVersion, identity.IcId, identity.WorkflowId, topology, captures, request);

            Assert.Empty(selectionIssues);
            Assert.False(prepared);
            Assert.Null(preparation);
            FirmwareMapResolutionResult resolution = Assert.IsType<FirmwareMapResolutionResult>(mapResolution);
            Assert.Equal(FirmwareMapResolutionStatus.Rejected, resolution.Status);
            Assert.Equal(rejectionKind, resolution.RejectionKind);
            Assert.Empty(preparationIssues);
            Assert.False(actual.IsCompiled);
            CompositionIssue expected = new("profile.v2.compile.preparation-not-admitted",
                "The selected trusted V2 profile was not admitted to its canonical image map.");
            Assert.Empty(IcContractStructuralComparer.AllDifferences(
                expected, Assert.Single(actual.Issues), "Preparation.Issues[0]"));
        }
    }
}
