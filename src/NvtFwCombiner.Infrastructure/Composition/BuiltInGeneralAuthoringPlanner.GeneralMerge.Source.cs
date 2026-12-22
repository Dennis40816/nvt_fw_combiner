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
        capacity = capacities.Count > 1 && issues.Count == 0 ? capacities[^1] : 0;
        return capacity > 0;
    }
}
