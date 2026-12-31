// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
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
        return WithCatalog(() => Publication.CreateOwnedFullImageMetadataPlans());
    }

    public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
    {
        return WithCatalog(() => Publication.LoadOwnedConfigurationFamily());
    }

    private BuiltInFirmwareSourceResult<T> RefuseMetadata<T>(string fact,
        ImmutableArray<BuiltInFirmwareMetadataItemRefusal> items)
    {
        return WithCatalog<T>(() => IcBuiltInFirmwarePublication.RefuseMetadata<T>(fact, items));
    }

    private BuiltInFirmwareSourceResult<T> WithCatalog<T>(Func<BuiltInFirmwareSourceResult<T>> read)
    {
        return Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<T>.Refused(refused.Refusal)
            : read();
    }
}
