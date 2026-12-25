// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext> ReadGeneralMergeParent(string icId)
    {
        BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>> result =
            ReadGeneralMergeSavedRuleParents();
        return result is BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Refused refused
            ? new BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Refused(refused.Refusal)
            : result.Require().TryGetValue(icId, out SavedRuleV2GeneralMergeAdmissionContext? parent)
                ? new BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Available(parent)
                : Missing<SavedRuleV2GeneralMergeAdmissionContext>("GeneralMerge.RoutePublication");
    }

    public BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(string icId, V2LogicalOutputCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext> parent = ReadGeneralMergeParent(icId);
        if (parent is BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.GeneralMerge, "not-applicable", "generic");
        IcPublishedRoute row = Publication.FindDynamicPublication(identity)!.Value.Route;
        return Compilation.CompileLogicalOutput(identity, row.Publication.Selections[0],
            request, specializeLogicalOutput: true);
    }
}
