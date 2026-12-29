// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    /// <summary>Reads the one normalized metadata snapshot for the capture.</summary>
    internal BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> ReadMetadataFamilies()
    {
        return WithCatalog(() => Publication.ReadMetadataFamilies());
    }
}
