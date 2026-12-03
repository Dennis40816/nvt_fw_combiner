// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    internal static string[] SelectApplicableInputSlots(IEnumerable<string> applicable, int minimum, IReadOnlySet<string>? requested)
    {
        return requested is null ? [.. applicable.Take(minimum)] : [.. applicable.Where(requested.Contains)];
    }
}
