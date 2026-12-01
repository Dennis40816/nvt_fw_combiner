// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Metadata;

public sealed partial record MetadataPlanSourceIdentity
{
    /// <summary>Creates an IC source identity without claiming bundle or family custody.</summary>
    public static MetadataPlanSourceIdentity ForIcSource(string profileId, string profileVersion, IcCompilationIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return new MetadataPlanSourceIdentity(profileId, profileVersion, identity.UnitH3)
        {
            IcIdentity = identity,
        };
    }

    /// <summary>Exact IC compilation closure, or null for a family-backed plan.</summary>
    public IcCompilationIdentity? IcIdentity { get; private init; }
}
