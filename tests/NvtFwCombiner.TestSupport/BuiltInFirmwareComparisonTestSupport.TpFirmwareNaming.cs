// Copyright (c) 2026. All rights reserved.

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

namespace NvtFwCombiner.TestSupport;

/// <summary>
/// The V2 side of the comparison host. The V2 declarations predate the mandatory Normal AB TPFW intermediate,
/// so this source borrows exactly one fact from the IC rule of the same route: its TPFW naming declaration.
/// Every other declaration, compilation and byte comes from V2 (docs/contracts/predecessor-comparison-v1.md).
/// Linked into Bootstrap and UI smoke tests with the comparison host builder.
/// Delete this wrapper with the V2 source, or when V2 declares its own TPFW naming.
/// </summary>
internal sealed class V2ComparisonFirmwareSource(V2BuiltInFirmwareSource v2) : IBuiltInFirmwareSource
{
    public BuiltInProfileAdmission? Current => v2.Current;

    public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
    {
        // The IC rule adapter lives as long as this V2 adapter and loads the IC catalog on the first AB query.
        return new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available(
            new TpFirmwareNamingAdapter(v2.CreateDynamicCompiler().Require(),
                new Lazy<ICanonicalDynamicCompilationAdapter>(static () =>
                    CompositionHostServices.CreateBuiltInFirmwareSource().CreateDynamicCompiler().Require())));
    }

    public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
    {
        return v2.CreateCatalogBindings();
    }

    public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
    {
        return v2.LoadConfigurationFamily();
    }

    public BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus()
    {
        return v2.ReadAdmissionStatus();
    }

    public BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        BuiltInGeneralMergeContractRequest request)
    {
        return v2.ReadGeneralMergeContracts(request);
    }

    public BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(BuiltInGeneralMergeContractRequest request)
    {
        return v2.CompileLogicalOutput(request);
    }

    public BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> ReadCtrlRamRoute(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength)
    {
        return v2.ReadCtrlRamRoute(plan, referenceLength);
    }

    public BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveAbReferenceRoute(string icId, string number)
    {
        return v2.ResolveAbReferenceRoute(icId, number);
    }

    public BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference)
    {
        return v2.ReadAbCtrlRamRoute(identity, reference);
    }

    public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
    {
        return v2.ValidateAbReference(layout, reference);
    }

    public BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId)
    {
        return v2.ReadCtrlRamBaseNvtEndFlag(icId);
    }

    public BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        return v2.ResolveMetadataDefinition(reference);
    }

    public BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        return v2.CreateCapabilityDisclosure(definitions, dynamicDefinitions);
    }

    public BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans()
    {
        return v2.CreateFullImageMetadataPlans();
    }

    public BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId)
    {
        return v2.ReadPostbuildProfile(processorId);
    }

    public BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion)
    {
        return v2.ReadTpFlashMap(icId, commonFwVersion);
    }

    public BuiltInFirmwareSourceResult<CtrlRamV2Route> ReadCtrlRamRoute(CtrlRamV2RouteKey key)
    {
        return v2.ReadCtrlRamRoute(key);
    }

    public BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId)
    {
        return v2.ReadExternalInvocation(processorId);
    }

    private sealed class TpFirmwareNamingAdapter(
        ICanonicalDynamicCompilationAdapter v2, Lazy<ICanonicalDynamicCompilationAdapter> icRules)
        : ICanonicalDynamicCompilationAdapter
    {
        public bool TryGetAbAuthoringDefinition(CapabilityRouteIdentity identity,
            out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues)
        {
            if (!v2.TryGetAbAuthoringDefinition(identity, out CanonicalAbAuthoringDefinition? declared, out issues) ||
                declared is null)
            {
                definition = declared;
                return false;
            }

            if (declared.TpFirmwareNaming is not null)
            {
                throw new InvalidOperationException(
                    $"V2 now declares TPFW naming for {identity.RouteId}; remove the comparison borrow.");
            }

            // The single borrow: the IC rule's locked TPFW naming declaration for the same route.
            CompiledOutputNamingRequirement naming = icRules.Value.TryGetAbAuthoringDefinition(identity,
                out CanonicalAbAuthoringDefinition? rule, out IReadOnlyList<CompositionIssue> icIssues) &&
                rule?.TpFirmwareNaming is { } declaredByRule
                ? declaredByRule
                : throw new InvalidOperationException($"The IC rule declares no TPFW naming for {identity.RouteId}: " +
                    string.Join("; ", icIssues.Select(static issue => $"{issue.Code}: {issue.Message}")));
            definition = new CanonicalAbAuthoringDefinition(declared.ProfileId, declared.ProfileVersion,
                declared.BundleContentHash, declared.Family, declared.InputBindings, declared.TpAInputBinding,
                declared.TpBInputBinding, declared.SelectionGroupMemberSlotIds,
                declared.UnofferedAuxiliaryGroupMemberSlotIds, naming);
            return true;
        }

        public CanonicalMapSelectionPrerequisite? GetMapSelectionPrerequisite(string icId, string workflowId)
        {
            return v2.GetMapSelectionPrerequisite(icId, workflowId);
        }

        public MetadataPlanDefinition? GetDeclaredMapMetadataPlan(string icId, string workflowId)
        {
            return v2.GetDeclaredMapMetadataPlan(icId, workflowId);
        }

        public bool TryGetSourceEnvelopeMapVariant(string icId, string workflowId, long? sourceLength,
            out string? mapVariant, out IReadOnlyList<CompositionIssue> issues)
        {
            return v2.TryGetSourceEnvelopeMapVariant(icId, workflowId, sourceLength, out mapVariant, out issues);
        }

        public IReadOnlyList<long> GetMapCapacities(string icId, string workflowId,
            out IReadOnlyList<CompositionIssue> issues)
        {
            return v2.GetMapCapacities(icId, workflowId, out issues);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyCollection<string>? selectedInputSlotIds, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadataPlan, out IReadOnlyList<CompositionIssue> issues,
            TopologySelection? requestedTopology = null)
        {
            v2.Compile(identity, requestedMapCapacity, selectedInputSlotIds, out composition, out metadataPlan,
                out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null)
        {
            v2.Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, out composition,
                out metadataPlan, out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            string? explicitMapId, out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null)
        {
            v2.Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, explicitMapId,
                out composition, out metadataPlan, out issues, requestedTopology);
        }
    }
}
