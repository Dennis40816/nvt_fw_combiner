// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

// Association and provenance are declarations. Policy still owns publication;
// selector/compiler admission still owns executable firmware behavior.
internal sealed partial record IcPublishedRoute(
    string RouteId, IcCatalogRoutePublication Publication,
    ImmutableArray<IcPublishedProfile> Profiles,
    ImmutableArray<string> RequestFacts, ImmutableArray<string> DiscriminatorFacts);

internal sealed partial record IcPublishedProfile(
    string ProfileId, string ProfileVersion, IcPublishedPromotion Promotion,
    ImmutableArray<string> EvidenceRefs)
{
    internal string? SourceEnvelopeScope { get; init; }
    internal AbCodeDefinition? Ab { get; init; }
    internal ImmutableArray<IcPublishedMetadataBinding> MetadataPlan { get; init; }
}

internal sealed record IcPublishedMetadataBinding(
    string Id, IcMetadataViewSource? Source, string? MapId,
    ImmutableArray<FirmwareMetadataReferenceTarget> Targets, ImmutableArray<string> EvidenceRefs)
{
    internal string? SpaceId { get; init; }
    internal string? StructureId { get; init; }
    internal ImmutableArray<string> Purposes { get; init; }
}

internal sealed record IcPublishedPromotion(string Stage, ImmutableArray<IcPublishedBlocker> Blockers);

internal sealed record IcPublishedBlocker(
    string BlockerId, string Kind, string Reason, ImmutableArray<string> EvidenceRefs);
