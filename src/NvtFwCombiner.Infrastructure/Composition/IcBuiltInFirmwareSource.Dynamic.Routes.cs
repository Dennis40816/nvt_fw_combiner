// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadDynamicRoute(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        if (Publication.FindDynamicPublication(identity) is not { } published)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.ExactPublishedRoute");
        }
        if (Publication.ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(association);
        }
        IcPublishedRoute row = published.Route;
        return IcDocument.Bind(() => identity.WorkflowId switch
        {
            ExperienceIds.GeneralMerge => Publication.ReadLogicalDynamicPublication(identity, published),
            ExperienceIds.CtrlRamReplace => ReadCtrlRamDynamicPublication(identity, published),
            _ when ExperienceIds.IsCompiledMerge(identity.WorkflowId) && IcBuiltInFirmwareRouteCompilation.IsRuntimeDynamic(row, published.Facts) =>
                Publication.ReadMapBoundDynamicPublication(identity, published),
            _ => Missing<CanonicalDynamicRoute>("Dynamic.Publication.CompilationContract"),
        }, IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>);
    }
}
