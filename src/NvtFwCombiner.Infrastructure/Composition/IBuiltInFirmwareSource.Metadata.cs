// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId, ReadOnlySpan<byte> baseBytes);

    BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference);

    BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions);

    BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans();
}

// A located IC declaration is not an exact family/provider identity. Keep the
// diagnostic projection request distinct from the production resolver request.
internal sealed record BuiltInIcMetadataFieldRequest(string SourcePath, string LayoutId, string FieldId);

internal sealed record BuiltInFirmwareMetadataItemRefusal(string Item, ImmutableArray<string> MissingFacts);

internal sealed partial record BuiltInFirmwareSourceRefusal
{
    internal ImmutableArray<BuiltInFirmwareMetadataItemRefusal> MetadataItems { get; init; } = [];
}
