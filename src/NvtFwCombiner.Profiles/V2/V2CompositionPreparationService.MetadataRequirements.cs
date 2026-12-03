// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPreparationService
{
    internal static HashSet<string> RequiredResolutionStructures(IEnumerable<string> required, IEnumerable<string> deferred)
    {
        HashSet<string> deferredIds = deferred.ToHashSet(StringComparer.Ordinal);
        return required.Where(id => !deferredIds.Contains(id)).ToHashSet(StringComparer.Ordinal);
    }
}
