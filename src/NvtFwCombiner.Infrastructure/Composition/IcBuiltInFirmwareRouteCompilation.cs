// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Infrastructure.Composition;

// Owns dynamic execution compilation; the source retains capture, publication and metadata.
internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private readonly IcBuiltInFirmwareSource _source;

    internal IcBuiltInFirmwareRouteCompilation(IcBuiltInFirmwareSource source)
    {
        _source = source;
    }

    internal ICanonicalDynamicCompilationAdapter CreateAdapter()
    {
        return new IcDynamicCompilationAdapter(this);
    }
}
