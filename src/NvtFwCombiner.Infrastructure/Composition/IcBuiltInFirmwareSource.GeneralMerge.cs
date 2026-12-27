// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<GeneralMergeParent> ReadGeneralMergeParent(string icId)
    {
        BuiltInFirmwareSourceResult<ImmutableDictionary<string, GeneralMergeParent>> result =
            ReadGeneralMergeSavedRuleParents();
        return result is BuiltInFirmwareSourceResult<ImmutableDictionary<string, GeneralMergeParent>>.Refused refused
            ? new BuiltInFirmwareSourceResult<GeneralMergeParent>.Refused(refused.Refusal)
            : result.Require().TryGetValue(icId, out GeneralMergeParent? parent)
                ? new BuiltInFirmwareSourceResult<GeneralMergeParent>.Available(parent)
                : Missing<GeneralMergeParent>("GeneralMerge.RoutePublication");
    }

    public BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(string icId, V2LogicalOutputCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<GeneralMergeParent> parent = ReadGeneralMergeParent(icId);
        if (parent is BuiltInFirmwareSourceResult<GeneralMergeParent>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.GeneralMerge, "not-applicable", "generic");
        IcPublishedRoute row = Publication.FindDynamicPublication(identity)!.Value.Route;
        return Compilation.CompileLogicalOutput(identity, row.Publication.Selections[0],
            request, specializeLogicalOutput: true);
    }
}
