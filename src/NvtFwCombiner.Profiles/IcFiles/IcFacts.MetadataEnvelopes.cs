// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial record IcFacts
{
    internal ImmutableArray<IcMetadataFamilyEnvelope> MetadataFamilies { get; init; } = [];
}

// The source hash is an explicit migration reference, never the identity of the
// new IC tree. Public products use the admitted receipt's identity instead.
internal sealed record IcMetadataFamilyEnvelope(
    string DocumentJson, string SourceContentHash,
    bool MetadataProvider, bool DisclosureProvider, bool ConfigurationProvider,
    SourceMark Mark);
