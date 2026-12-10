// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInGeneralAuthoringPlanner
{
    private bool TryGetGeneralMergeDefaultCapacity(string icId, out long capacity,
        out IReadOnlyList<CompositionIssue> issues)
    {
        BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> result = _firmwareSource.CreateDynamicCompiler();
        capacity = 0;
        issues = result.GetIssues();
        if (result is BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Refused)
        {
            return false;
        }
        IReadOnlyList<long> capacities = result.Require().GetMapCapacities(icId, ExperienceIds.StandardMerge, out issues);
        // General Merge retains its own default independently of Standard Merge metadata templates.
        capacity = issues.Count == 0 && icId is "NT51950" or "NT51951" ? 0x100000
            : capacities.Count > 1 && issues.Count == 0 ? capacities[^1] : 0;
        return capacity > 0;
    }
}
