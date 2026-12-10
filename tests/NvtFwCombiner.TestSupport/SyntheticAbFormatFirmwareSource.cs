// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap and UI smoke tests. It forwards every built-in source fact unchanged and adds
// only the test-owned SyntheticAbFormatFamily policy to the AB family that Application already reads.
internal sealed class SyntheticAbFormatFirmwareSource(IBuiltInFirmwareSource inner) : IBuiltInFirmwareSource
{
    /// <summary>A real host whose AB family also offers the synthetic configurable format.</summary>
    /// <param name="configurationPath">Saved format file; null keeps the host's default path under local state.</param>
    /// <param name="environment">External tool loader; null uses a default loader.</param>
    /// <param name="localStateDirectory">Host local state; null creates an isolated folder.</param>
    internal static CompositionHostServices CreateHost(string? configurationPath,
        ExternalProcessorEnvironmentLoader? environment = null, string? localStateDirectory = null)
    {
        return CompositionHostServices.Create(environment ?? new ExternalProcessorEnvironmentLoader(), loadPolicy: null,
            localStateDirectory ?? IsolatedLocalState.CreateDirectory(), configurationPath: configurationPath,
            builtInFirmwareSource: new SyntheticAbFormatFirmwareSource(CompositionHostServices.CreateBuiltInFirmwareSource()));
    }

    public BuiltInProfileAdmission? Current => inner.Current;

    public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
    {
        return inner.CreateCatalogBindings();
    }

    public BuiltInFirmwareCatalogBindings CreateDeferredCatalogBindings()
    {
        return inner.CreateDeferredCatalogBindings();
    }

    public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
    {
        BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> result = inner.CreateDynamicCompiler();
        return result is BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available available
            ? new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available(new Adapter(available.Value))
            : result;
    }

    public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
    {
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> result = inner.LoadConfigurationFamily();
        return result is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Available available
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Available(
                SyntheticAbFormatFamily.AddConfigurableFormat(available.Value))
            : result;
    }

    public BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus()
    {
        return inner.ReadAdmissionStatus();
    }

    public BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        BuiltInGeneralMergeContractRequest request)
    {
        return inner.ReadGeneralMergeContracts(request);
    }

    public BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(BuiltInGeneralMergeContractRequest request)
    {
        return inner.CompileLogicalOutput(request);
    }

    public BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> ReadCtrlRamRoute(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength)
    {
        return inner.ReadCtrlRamRoute(plan, referenceLength);
    }

    public BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveAbReferenceRoute(string icId, string number)
    {
        return inner.ResolveAbReferenceRoute(icId, number);
    }

    public BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference)
    {
        return inner.ReadAbCtrlRamRoute(identity, reference);
    }

    public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
    {
        return inner.ValidateAbReference(layout, reference);
    }

    public BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId)
    {
        return inner.ReadCtrlRamBaseNvtEndFlag(icId);
    }

    public BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        return inner.ResolveMetadataDefinition(reference);
    }

    public BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        return inner.CreateCapabilityDisclosure(definitions, dynamicDefinitions);
    }

    public BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans()
    {
        return inner.CreateFullImageMetadataPlans();
    }

    public BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId)
    {
        return inner.ReadPostbuildProfile(processorId);
    }

    public BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion)
    {
        return inner.ReadTpFlashMap(icId, commonFwVersion);
    }

    public BuiltInFirmwareSourceResult<CtrlRamV2Route> ReadCtrlRamRoute(CtrlRamV2RouteKey key)
    {
        return inner.ReadCtrlRamRoute(key);
    }

    public BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId)
    {
        return inner.ReadExternalInvocation(processorId);
    }

    // Only the AB authoring family changes; compilation, maps and publication stay the built-in adapter's.
    private sealed class Adapter(ICanonicalDynamicCompilationAdapter inner) : ICanonicalDynamicCompilationAdapter
    {
        private readonly ConditionalWeakTable<CanonicalAbAuthoringDefinition, CanonicalAbAuthoringDefinition> _definitions = [];

        public CanonicalMapSelectionPrerequisite? GetMapSelectionPrerequisite(string icId, string workflowId)
        {
            return inner.GetMapSelectionPrerequisite(icId, workflowId);
        }

        public MetadataPlanDefinition? GetDeclaredMapMetadataPlan(string icId, string workflowId)
        {
            return inner.GetDeclaredMapMetadataPlan(icId, workflowId);
        }

        public bool TryGetSourceEnvelopeMapVariant(string icId, string workflowId, long? sourceLength,
            out string? mapVariant, out IReadOnlyList<CompositionIssue> issues)
        {
            return inner.TryGetSourceEnvelopeMapVariant(icId, workflowId, sourceLength, out mapVariant, out issues);
        }

        public bool TryGetAbAuthoringDefinition(CapabilityRouteIdentity identity,
            out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues)
        {
            bool found = inner.TryGetAbAuthoringDefinition(identity, out CanonicalAbAuthoringDefinition? original, out issues);
            definition = original is null ? null : _definitions.GetValue(original, static source => new CanonicalAbAuthoringDefinition(
                source.ProfileId, source.ProfileVersion, source.BundleContentHash,
                SyntheticAbFormatFamily.AddConfigurableFormat(source.Family), source.InputBindings,
                source.TpAInputBinding, source.TpBInputBinding, source.SelectionGroupMemberSlotIds,
                source.UnofferedAuxiliaryGroupMemberSlotIds));
            return found;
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
            inner.Compile(identity, requestedMapCapacity, selectedInputSlotIds, out composition, out metadataPlan,
                out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null)
        {
            inner.Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, out composition,
                out metadataPlan, out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            string? explicitMapId, out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null)
        {
            inner.Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, explicitMapId,
                out composition, out metadataPlan, out issues, requestedTopology);
        }
    }
}
