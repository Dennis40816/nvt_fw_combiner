// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadDeclaredDynamicRoute(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        IcPublishedRoute? row = FindDynamicPublication(identity);
        if (row is null || row.Publication.Selections.IsEmpty)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.ExactPublishedRoute");
        }
        if (ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(association);
        }
        if (identity.WorkflowId == ExperienceIds.GeneralMerge)
        {
            return Publication.ReadLogicalDynamicPublication(identity, row);
        }
        if (identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            return ReadCtrlRamDynamicPublication(identity, row);
        }
        if ((identity.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge) && _compilation.IsRuntimeDynamic(identity))
        {
            return Publication.ReadMapBoundDynamicPublication(identity, row);
        }
        return Publication.ReadGeneralReplacePublication(identity, row);
    }

    internal IcPublishedRoute? FindDynamicPublication(CapabilityRouteIdentity identity)
    {
        return Publication.FindDynamicPublication(identity);
    }

    internal ImmutableArray<(string MapId, IcLayout Layout)> ReadDynamicLayouts(string icId, string workflowId)
    {
        return Publication.ReadDynamicLayouts(icId, workflowId);
    }
}
