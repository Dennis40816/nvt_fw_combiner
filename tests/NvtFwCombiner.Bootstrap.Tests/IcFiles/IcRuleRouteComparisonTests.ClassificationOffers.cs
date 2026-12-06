// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Classification consumes offered selections without weakening declaration or refusal authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Closed LDC declarations preserve complete Standard classification parity with V2.</summary>
        [Theory]
        [InlineData(0x80000)]
        [InlineData(0x100000)]
        public async Task ClosedLdcStandardClassificationMatchesV2(int capacity)
        {
            CompositionHostServices ic = await Comparison.CtrlRamHostAsync(true);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            byte[] candidate = CtrlRamHostInputs("nt51951-fw200-single-auto-prj-695-20260718", capacity)[CompositionSlotIds.ReplaceBase];
            FirmwareArtifactClassificationResolver actualResolver = new(ic.Catalog, ic.Compiler);
            FirmwareArtifactClassificationResolver expectedResolver = new(v2.Catalog, v2.Compiler);

            CompiledFirmwareArtifactClassification expected = Assert.IsType<CompiledFirmwareArtifactClassification>(
                expectedResolver.Resolve("NT51951", null, candidate));
            CompiledFirmwareArtifactClassification actual = Assert.IsType<CompiledFirmwareArtifactClassification>(
                actualResolver.Resolve("NT51951", null, candidate));

            Assert.Equal(CompiledFirmwareArtifactKind.FlashCode, expected.Kind);
            Assert.Equal(expected.Kind, actual.Kind);
            Assert.Equal(expected.Signals, actual.Signals);
            Assert.Empty(ic.Compiler.GetPublishedDynamicSelectionGroupMemberSlotIds(
                "NT51951", ExperienceIds.StandardMerge, "selector-free"));
        }

        /// <summary>AB authoring offers one optional auxiliary input beside the unchanged DP mode group.</summary>
        [Fact]
        public void OptionalLdcAbAuthoringOffersOneAuxiliaryMember()
        {
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            CanonicalAbAuthoringDefinition definition = Comparison.Products.DynamicSource.ReadAbAuthoringDefinition(identity).Require();
            Assert.Equal(["dp-ab-input"], definition.SelectionGroupMemberSlotIds);
            Assert.DoesNotContain("ldc-input", definition.UnofferedAuxiliaryGroupMemberSlotIds);
            Assert.Equal(["ldc-input"], definition.AuxiliaryGroupMemberSlotIds);
            _ = Assert.Single(definition.InputBindings, static binding => binding.SlotId == "ldc-input");
        }

        /// <summary>Standard stays closed and AB offers exactly its two approved optional selection groups.</summary>
        [Theory]
        [InlineData(ExperienceIds.StandardMerge, "nt51951-standard-merge-512k")]
        [InlineData(ExperienceIds.StandardMerge, "nt51951-standard-merge-1024k")]
        [InlineData(ExperienceIds.AbMerge, "nt51951-ab-merge-1024k")]
        public void LdcPublicationOffersOnlyDeclaredSelections(string workflow, string map)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(map);
            CapabilityRouteIdentity identity = new("NT51951", workflow, "selector-free", map);
            CanonicalDynamicRoute actual = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();
            CanonicalDynamicRoute expected = Comparison.Products.LoadDynamicPublication(identity);

            Assert.Contains("ldc-input", actual.CompilationContract.SemanticBindingIds);
            string[] offered = workflow == ExperienceIds.AbMerge
                ? [.. expected.CompilationContract.OfferedSelectionGroupMemberSlotIds, "ldc-input"]
                : [.. expected.CompilationContract.OfferedSelectionGroupMemberSlotIds];
            Assert.Equal(offered, actual.CompilationContract.OfferedSelectionGroupMemberSlotIds);
            Assert.Equal(Comparison.Products.Policy.Routes.First(route => route.Identity == identity).CapabilityFingerprint,
                actual.CapabilityFingerprint);
        }

        /// <summary>A real offered member is attempted and its typed refusal still prevents classification.</summary>
        [Fact]
        public async Task RefusedOfferedSelectionPreventsClassification()
        {
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);
            RefusedOfferedSelectionAdapter adapter = new(new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource).CreateAdapter());
            CanonicalCapabilityCompilerAdapter compiler = new(host.Catalog, adapter);
            ResolvedCapabilityRoute route = Assert.Single(host.Catalog.GetCurrentSnapshot().DynamicRoutes,
                static route => route.Identity.IcId == "NT51928" && route.Identity.WorkflowId == ExperienceIds.StandardMerge);
            Assert.Contains("ldc-input", route.CompilationContract.OfferedSelectionGroupMemberSlotIds);
            Assert.True(compiler.TryCompilePublishedClassificationCandidate(route, [], out _));
            byte[] candidate = CtrlRamHostInputs("nt51926-fw200-single-auto-prj-597-20260718", 0x40000)[CompositionSlotIds.ReplaceBase];
            FirmwareArtifactClassificationResolver resolver = new(host.Catalog, compiler);

            Assert.Null(resolver.Resolve("NT51928", null, candidate));
            Assert.Equal(1, adapter.RefusalCount);
        }
    }

    private sealed class RefusedOfferedSelectionAdapter(ICanonicalDynamicCompilationAdapter inner) : ICanonicalDynamicCompilationAdapter
    {
        internal int RefusalCount { get; private set; }

        public bool TryGetAbAuthoringDefinition(CapabilityRouteIdentity identity,
            out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues)
        {
            return inner.TryGetAbAuthoringDefinition(identity, out definition, out issues);
        }

        public IReadOnlyList<long> GetMapCapacities(string icId, string workflowId, out IReadOnlyList<CompositionIssue> issues)
        {
            return inner.GetMapCapacities(icId, workflowId, out issues);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyCollection<string>? selectedInputSlotIds, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadataPlan, out IReadOnlyList<CompositionIssue> issues,
            TopologySelection? requestedTopology = null)
        {
            if (selectedInputSlotIds?.Contains("ldc-input", StringComparer.Ordinal) == true)
            {
                RefusalCount++;
                composition = null;
                metadataPlan = null;
                issues = [new CompositionIssue("test.offered-selection-refused", "Synthetic refusal of an offered member.")];
                return;
            }
            inner.Compile(identity, requestedMapCapacity, selectedInputSlotIds,
                out composition, out metadataPlan, out issues, requestedTopology);
        }
    }
}
