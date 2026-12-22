// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    /// <summary>Reads the one normalized metadata snapshot for the capture.</summary>
    internal BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> ReadMetadataFamilies()
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused(refused.Refusal)
            : Publication.ReadMetadataFamilies();
    }

    private BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveOwnedMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused(refused.Refusal)
            : Publication.ResolveOwnedMetadataDefinition(reference);
    }

    private BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadOwnedConfigurationFamily()
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused(refused.Refusal)
            : Publication.LoadOwnedConfigurationFamily();
    }

    private BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateOwnedFullImageMetadataPlans()
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Refused(refused.Refusal)
            : Publication.CreateOwnedFullImageMetadataPlans();
    }
}
