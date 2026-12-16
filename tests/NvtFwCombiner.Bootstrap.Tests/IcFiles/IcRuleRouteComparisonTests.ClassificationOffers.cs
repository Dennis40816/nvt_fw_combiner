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

        /// <summary>AB authoring projects the published optional LDC slot.</summary>
        [Fact]
        public void PublishedLdcAbAuthoringOffersTheOptionalMember()
        {
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            CanonicalAbAuthoringDefinition definition = Comparison.Products.DynamicSource.ReadAbAuthoringDefinition(identity).Require();
            Assert.Equal(["dp-ab-input", "ldc-input"], definition.SelectionGroupMemberSlotIds);
            Assert.Empty(definition.UnofferedAuxiliaryGroupMemberSlotIds);
            Assert.Contains(definition.InputBindings, static binding => binding.SlotId == "ldc-input");
        }

        /// <summary>A real offered member is attempted and its typed refusal still prevents classification.</summary>
        [Fact]
        public async Task RefusedOfferedSelectionPreventsClassification()
        {
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();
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
