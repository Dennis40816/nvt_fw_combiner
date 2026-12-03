// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    // The caller compares every ordered pair, so neither missing groups nor shared definitions depend on route order.
    private static bool SameMapBoundGroups(IcRuleSelection first, IcRuleSelection next)
    {
        return first.Contract!.Groups.All(group =>
            next.Contract!.Groups.FirstOrDefault(item => item.Definition.GroupId == group.Definition.GroupId) is { } candidate
                ? candidate.Definition.MinimumSelected == group.Definition.MinimumSelected &&
                    candidate.Definition.MaximumSelected == group.Definition.MaximumSelected &&
                    candidate.Definition.MemberSlotIds.SequenceEqual(group.Definition.MemberSlotIds, StringComparer.Ordinal)
                : group.Definition.MinimumSelected == 0 &&
                    group.Definition.MemberSlotIds.All(id => IcContractProjector.IsNotAnInput(next, id)));
    }
}
