// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    /// <summary>Projects the closed map set and its shared input and topology contract.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ProjectMapBoundPublication(CapabilityRouteIdentity identity,
        IcPublishedProfile profile, IReadOnlyList<IcRuleSelection> selections,
        FirmwareFamilyResolutionDefinition family, string unitHash)
    {
        return Publication.ProjectMapBoundPublication(identity, profile, selections, family, unitHash);
    }
}
