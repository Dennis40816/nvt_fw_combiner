// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    /// <summary>Projects AB authoring bindings from an already published declaration.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition> ReadAbAuthoringDefinition(CapabilityRouteIdentity identity)
    {
        BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = ReadDynamicRoute(identity);
        return publication is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused refused
            ? new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused(refused.Refusal)
            : Publication.ReadAbAuthoringDefinition(identity, publication.Require());
    }
}
