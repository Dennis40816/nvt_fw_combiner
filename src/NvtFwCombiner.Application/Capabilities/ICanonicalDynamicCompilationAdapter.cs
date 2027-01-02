using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Domain.Firmware;

#pragma warning disable CS1591 // Infrastructure adapter contracts are not end-user API.

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>
/// Compiles one profile-owned dynamic route selected by the current canonical
/// publication. Application retains publication and binding authority.
/// </summary>
public interface ICanonicalDynamicCompilationAdapter
{
    /// <summary>Resolves the declared finishing step without recompiling the accepted payload.</summary>
    (VendorFooterDefinition? Footer, CompositionIssue? Issue) ResolveVendorFooter(
        string routeId, CompiledComposition admitted, VendorFooterIntent intent)
    {
        return (null, new CompositionIssue(CompositionPlanningIssueCodes.VendorFooterHostAdmissionRequired,
            "A vendor footer requires an admitted IC composition."));
    }

    /// <summary>Recognizes an input footer only through the declared routes and methods of one workflow.</summary>
    (VendorFooterReadResult Payload, VendorFooterIntent? Intent) ReadVendorFooter(
        string icId, string workflowId, ReadOnlySpan<byte> bytes)
    {
        return (VendorFooterReader.Read(bytes, [], new Dictionary<byte, string>()), null);
    }

    /// <summary>Returns a canonical fixed-capacity map-selection prerequisite, when declared.</summary>
    CanonicalMapSelectionPrerequisite? GetMapSelectionPrerequisite(string icId, string workflowId)
    {
        return null;
    }

    /// <summary>Returns the fixed declared metadata layout for a map-selection prerequisite, when available.</summary>
    MetadataPlanDefinition? GetDeclaredMapMetadataPlan(string icId, string workflowId)
    {
        return null;
    }

    /// <summary>Reads the profile-declared route key for a captured source extent without compiling it.</summary>
    bool TryGetSourceEnvelopeMapVariant(
        string icId,
        string workflowId,
        long? sourceLength,
        out string? mapVariant,
        out IReadOnlyList<CompositionIssue> issues)
    {
        mapVariant = null;
        issues = [];
        return false;
    }

    /// <summary>Projects one exact AB registration without compiling a map; other workflows are unavailable.</summary>
    bool TryGetAbAuthoringDefinition(
        CapabilityRouteIdentity identity,
        out CanonicalAbAuthoringDefinition? definition,
        out IReadOnlyList<CompositionIssue> issues);

    IReadOnlyList<long> GetMapCapacities(
        string icId,
        string workflowId,
        out IReadOnlyList<CompositionIssue> issues);

    void Compile(
        CapabilityRouteIdentity identity,
        long? requestedMapCapacity,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        out CompiledComposition? composition,
        out MetadataPlanDefinition? metadataPlan,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null);

    /// <summary>
    /// Compiles from captured immutable source artifacts. Legacy adapters fail closed rather
    /// than silently downgrading the request to the length-only overload.
    /// </summary>
    void Compile(
        CapabilityRouteIdentity identity,
        long? requestedMapCapacity,
        IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        out CompiledComposition? composition,
        out MetadataPlanDefinition? metadataPlan,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(capturedArtifacts);
        composition = null;
        metadataPlan = null;
        issues = [new CompositionIssue(
            CapabilityCatalogIssueCodes.DynamicCapturedCompilationUnsupported,
            "This dynamic compiler does not support captured source artifacts.")];
    }

    /// <summary>Compiles an explicit declared layout for classification; adapters must opt in or fail closed.</summary>
    void Compile(
        CapabilityRouteIdentity identity,
        long? requestedMapCapacity,
        IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        string? explicitMapId,
        out CompiledComposition? composition,
        out MetadataPlanDefinition? metadataPlan,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null, byte? outputFillByte = null)
    {
        if (explicitMapId is null && outputFillByte is null)
        {
            Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds,
                out composition, out metadataPlan, out issues, requestedTopology);
            return;
        }
        composition = null;
        metadataPlan = null;
        issues = [new CompositionIssue(CapabilityCatalogIssueCodes.DynamicExplicitMapUnsupported,
            "This dynamic compiler does not support explicit classification maps.")];
    }
}
