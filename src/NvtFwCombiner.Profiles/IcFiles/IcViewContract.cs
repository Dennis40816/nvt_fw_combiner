// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

// Declarations only. The existing profile normalizer and Domain graph remain
// the admission owners; this snapshot supplies no executable policy.
internal sealed record IcViewContract(
    string Id,
    ImmutableArray<CompositionInputSlotDefinition> Inputs,
    ImmutableArray<IcInputBinding> Bindings,
    ImmutableArray<IcInputGroup> Groups,
    ImmutableArray<IcAccessRequirement> Access,
    ImmutableArray<IcPhysicalView> Views);

internal sealed record IcAccessRequirement(
    string RegionId, RegionAccessKind Access, string Reason, ImmutableArray<string> AllowedRegions);

internal sealed record IcPhysicalView(string Id, string Space, IcEndpoint Range);

internal sealed record IcInputGroup(InputSelectionGroupDefinition Definition, ImmutableArray<string> Applicable);

internal sealed record IcInputBinding(string SourceInput, CompiledInputSpaceBinding Definition);

internal sealed record IcReadView(
    string Id, string MapId, RegionAccessKind Access,
    ImmutableArray<string> Members, ImmutableArray<IcReadMetadataBinding> MetadataBindings,
    ImmutableArray<string> EvidenceRefs)
{
    internal IcMetadataViewSource? Source { get; init; }
    internal long CapacityBytes { get; init; }
}

internal sealed record IcReadMetadataBinding(
    string Id, string StructureId, ImmutableArray<FirmwareMetadataReferenceTarget> Targets, ImmutableArray<string> EvidenceRefs);
