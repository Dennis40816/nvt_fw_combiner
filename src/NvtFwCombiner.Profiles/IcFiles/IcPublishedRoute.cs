// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

// Association and provenance are declarations. Policy still owns publication;
// selector/compiler admission still owns executable firmware behavior.
internal sealed record IcPublishedRoute(
    string RouteId, IcCatalogRoutePublication Publication,
    ImmutableArray<IcPublishedProfile> Profiles,
    ImmutableArray<string> RequestFacts, ImmutableArray<string> DiscriminatorFacts);

internal sealed record IcPublishedProfile(
    string ProfileId, string ProfileVersion, IcPublishedPromotion Promotion,
    ImmutableArray<string> EvidenceRefs);

internal sealed record IcPublishedPromotion(string Stage, ImmutableArray<IcPublishedBlocker> Blockers);

internal sealed record IcPublishedBlocker(
    string BlockerId, string Kind, string Reason, ImmutableArray<string> EvidenceRefs);
