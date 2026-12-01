// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class V2BuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return BuiltInCanonicalMetadataDefinitionResolver.Instance.TryResolve(reference, out FirmwareMetadataStructureDefinition? definition)
            && definition is not null
            ? new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available(definition)
            : new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.MissingFact, "Metadata.ExactProviderDefinition"));
    }

    public BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        return new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Available(
            CanonicalCapabilityDisclosureInventory.Create(definitions, dynamicDefinitions));
    }

    public BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans()
    {
        return new BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Available(
            CanonicalFullImageMetadataInventory.Create());
    }
}
