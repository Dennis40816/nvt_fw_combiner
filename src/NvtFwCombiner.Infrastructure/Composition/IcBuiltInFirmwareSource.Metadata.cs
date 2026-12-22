// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return ResolveOwnedMetadataDefinition(reference);
    }

    public BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(dynamicDefinitions);
        return CreateDeclaredDisclosure(definitions, dynamicDefinitions);
    }

    public BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans()
    {
        return CreateOwnedFullImageMetadataPlans();
    }

    public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
    {
        return LoadOwnedConfigurationFamily();
    }

    // These independent read-only values are diagnostic products. They grant
    // no provider ownership, complete layout, integrity or route admission.
    /// <summary>Projects one diagnostic metadata definition from the declared field.</summary>
    internal BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ReadMetadataDefinition(
        BuiltInIcMetadataFieldRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused(refused.Refusal)
            : Publication.ReadMetadataDefinition(request);
    }

    /// <summary>Projects one diagnostic format policy from the declared field.</summary>
    internal BuiltInFirmwareSourceResult<FirmwareAbFormatPolicy> ReadFormatPolicy(BuiltInIcMetadataFieldRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<FirmwareAbFormatPolicy>.Refused(refused.Refusal)
            : Publication.ReadFormatPolicy(request);
    }

    private BuiltInFirmwareSourceResult<T> RefuseMetadata<T>(string fact,
        ImmutableArray<BuiltInFirmwareMetadataItemRefusal> items)
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<T>.Refused(refused.Refusal)
            : IcBuiltInFirmwarePublication.RefuseMetadata<T>(fact, items);
    }
}
